using EliteLevel.Updates;

namespace EliteLevel.Disc.App.Services;

/// <summary>
/// The public GitHub releases for EliteLevelSoftware/EliteLevelDiscfolio.
/// A token is not required. <see cref="TokenEnvironmentVariable"/> or a saved
/// <see cref="AppSettings.UpdateToken"/> is only an override for a private repository.
/// </summary>
public static class UpdateFeed
{
    public const string DefaultRepository = "https://github.com/EliteLevelSoftware/EliteLevelDiscfolio";
    public const string TokenEnvironmentVariable = "DISCFOLIO_UPDATE_TOKEN";

    public static string RepositoryUrl(string? configured)
    {
        var value = configured?.Trim() ?? "";
        if (value.Length == 0)
        {
            return DefaultRepository;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return value;
        }

        if (!uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            return value;
        }

        var repo = parts[1];
        if (repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            repo = repo[..^4];
        }

        return "https://github.com/" + parts[0] + "/" + repo;
    }

    public static bool IsGitHubRepository(string url)
    {
        const string prefix = "https://github.com/";
        if (!url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rest = url[prefix.Length..];
        var slash = rest.IndexOf('/');
        if (slash <= 0 || slash >= rest.Length - 1)
        {
            return false;
        }

        var repo = rest[(slash + 1)..];
        return repo.Length > 0 && !repo.Contains('/');
    }

    public static (string Owner, string Name) RepositoryParts(string url)
    {
        const string prefix = "https://github.com/";
        var rest = url[prefix.Length..];
        var slash = rest.IndexOf('/');
        return (rest[..slash], rest[(slash + 1)..]);
    }

    public static string InstallerAssetName(string version)
    {
        var suffix = OperatingSystem.IsWindows()
            ? "Windows-Setup.exe"
            : OperatingSystem.IsMacOS()
                ? "macOS-AppleSilicon.pkg"
                : "Linux-x64.AppImage";
        return "Discfolio-" + version + "-" + suffix;
    }

    public static bool IsInstalled()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("APPIMAGE")))
        {
            return true;
        }

        var directory = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (directory.Contains(".app" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || directory.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (HasUpdater(directory))
        {
            return true;
        }

        var parent = Path.GetDirectoryName(directory);
        return parent is not null && HasUpdater(parent);
    }

    public static string? ResolveToken(string? settingsToken)
    {
        var env = Environment.GetEnvironmentVariable(TokenEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(env))
        {
            return env.Trim();
        }

        if (!string.IsNullOrWhiteSpace(settingsToken))
        {
            return settingsToken.Trim();
        }

        return null;
    }

    public static async Task<PreparedUpdate> PrepareAsync(AppSettings settings, string currentVersion, IProgress<int>? progress, CancellationToken cancellationToken)
    {
        var url = RepositoryUrl(settings.UpdateSource);
        if (!IsGitHubRepository(url))
        {
            throw new InvalidOperationException("The update source is not a GitHub repository.");
        }

        if (!ReleaseVersion.TryParse(currentVersion, out var current))
        {
            throw new InvalidOperationException("The running version could not be read.");
        }

        var (owner, name) = RepositoryParts(url);
        using var client = new GitHubReleaseClient(owner, name, ResolveToken(settings.UpdateToken));
        var prerelease = settings.UpdateChannel == "prerelease";
        var release = prerelease
            ? UpdateSelector.Newest(await client.RecentAsync(cancellationToken).ConfigureAwait(false), includePrerelease: true)
            : await client.LatestStableAsync(cancellationToken).ConfigureAwait(false);
        var selection = UpdateSelector.Select(release, current, InstallerAssetName(release?.Version.ToString() ?? current.ToString()));
        if (selection.Kind == UpdateSelectionKind.UpToDate)
        {
            return PreparedUpdate.Current();
        }

        if (selection.Offer is null)
        {
            throw new InvalidOperationException("This release has no installer for this system, or SHA256SUMS.txt is missing.");
        }

        var directory = Path.Combine(Path.GetTempPath(), "EliteLevelSoftware", "updates");
        Directory.CreateDirectory(directory);
        var sumsPath = Path.Combine(directory, UpdateSelector.ChecksumAssetName);
        var installerPath = Path.Combine(directory, selection.Offer.Installer.Name);
        await client.DownloadAsync(selection.Offer.Checksums.DownloadUrl, sumsPath, null, cancellationToken).ConfigureAwait(false);
        var sums = await File.ReadAllTextAsync(sumsPath, cancellationToken).ConfigureAwait(false);
        if (!ChecksumFile.TryGetHash(sums, selection.Offer.Installer.Name, out var expected))
        {
            throw new InvalidOperationException("SHA256SUMS.txt does not list the installer.");
        }

        await client.DownloadAsync(selection.Offer.Installer.DownloadUrl, installerPath, progress, cancellationToken).ConfigureAwait(false);
        if (!ChecksumFile.Matches(installerPath, expected))
        {
            throw new InvalidOperationException("The installer does not match SHA256SUMS.txt.");
        }

        return PreparedUpdate.Ready(selection.Offer.Version.ToString(), installerPath);
    }

    public static string PublicError(Exception exception, string? token)
    {
        var message = exception.Message.Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (!string.IsNullOrEmpty(token))
        {
            message = message.Replace(token, "", StringComparison.Ordinal);
        }

        return message.Length > 180 ? message[..180] : message;
    }

    private static bool HasUpdater(string directory)
        => File.Exists(Path.Combine(directory, "Update.exe")) || File.Exists(Path.Combine(directory, "UpdateNix"));
}

public sealed record PreparedUpdate(bool UpToDate, string Version, string InstallerPath)
{
    public static PreparedUpdate Current() => new(true, "", "");

    public static PreparedUpdate Ready(string version, string installerPath) => new(false, version, installerPath);
}
