namespace EliteLevel.Paths;

/// <summary>Which desktop layout to resolve. Tests pass this in directly.</summary>
public enum DesktopPlatform
{
    Windows,
    MacOS,
    Linux
}

/// <summary>The four folders an Elite Level application uses for its own data.</summary>
public sealed record AppLocations(string Config, string Cache, string Logs, string Documents);

/// <summary>Roots used to build <see cref="AppLocations"/>. Null XDG values mean the usual home defaults.</summary>
public sealed class PathRoots
{
    public required string Home { get; init; }
    public required string RoamingAppData { get; init; }
    public required string LocalAppData { get; init; }
    public required string Documents { get; init; }
    public string? XdgConfigHome { get; init; }
    public string? XdgCacheHome { get; init; }
    public string? XdgDataHome { get; init; }
}

/// <summary>
/// Standard Elite Level Software folders. The company and application names are single path segments.
/// </summary>
public static class AppPaths
{
    public static AppLocations For(string company, string application)
        => For(company, application, DetectPlatform(), CurrentRoots());

    public static AppLocations For(string company, string application, DesktopPlatform platform, PathRoots roots)
    {
        ValidateSegment(company, nameof(company));
        ValidateSegment(application, nameof(application));
        ArgumentNullException.ThrowIfNull(roots);

        return platform switch
        {
            DesktopPlatform.Windows => new AppLocations(
                Path.Combine(roots.RoamingAppData, company, application),
                Path.Combine(roots.LocalAppData, company, application, "Cache"),
                Path.Combine(roots.LocalAppData, company, application, "Logs"),
                Path.Combine(roots.Documents, company, application)),
            DesktopPlatform.MacOS => new AppLocations(
                Path.Combine(roots.Home, "Library", "Application Support", company, application),
                Path.Combine(roots.Home, "Library", "Caches", company, application),
                Path.Combine(roots.Home, "Library", "Logs", company, application),
                Path.Combine(roots.Documents, company, application)),
            DesktopPlatform.Linux => new AppLocations(
                Path.Combine(FirstSet(roots.XdgConfigHome, Path.Combine(roots.Home, ".config")), company, application),
                Path.Combine(FirstSet(roots.XdgCacheHome, Path.Combine(roots.Home, ".cache")), company, application),
                Path.Combine(FirstSet(roots.XdgDataHome, Path.Combine(roots.Home, ".local", "share")), company, application, "logs"),
                Path.Combine(roots.Documents, company, application)),
            _ => throw new ArgumentOutOfRangeException(nameof(platform))
        };
    }

    public static DesktopPlatform DetectPlatform()
    {
        if (OperatingSystem.IsWindows())
        {
            return DesktopPlatform.Windows;
        }

        if (OperatingSystem.IsMacOS())
        {
            return DesktopPlatform.MacOS;
        }

        return DesktopPlatform.Linux;
    }

    public static PathRoots CurrentRoots()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(home))
        {
            home = Environment.GetEnvironmentVariable("HOME") ?? "";
        }

        return new PathRoots
        {
            Home = home,
            RoamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            XdgConfigHome = EmptyToNull(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME")),
            XdgCacheHome = EmptyToNull(Environment.GetEnvironmentVariable("XDG_CACHE_HOME")),
            XdgDataHome = EmptyToNull(Environment.GetEnvironmentVariable("XDG_DATA_HOME"))
        };
    }

    private static string FirstSet(string? preferred, string fallback)
        => string.IsNullOrWhiteSpace(preferred) ? fallback : preferred;

    private static string? EmptyToNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value;

    private static void ValidateSegment(string value, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (value is "." or ".."
            || value.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, ':', '*', '?', '"', '<', '>', '|']) >= 0)
        {
            throw new ArgumentException("The name must be a single path segment.", name);
        }
    }
}
