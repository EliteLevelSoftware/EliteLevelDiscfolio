using System.Net.Http.Headers;
using System.Text.Json;

namespace EliteLevel.Updates;

public sealed record RemoteAsset(string Name, string DownloadUrl, long Size);

public sealed record RemoteRelease(string Tag, ReleaseVersion Version, bool Prerelease, IReadOnlyList<RemoteAsset> Assets);

public enum UpdateSelectionKind
{
    UpToDate,
    MissingAsset,
    Ready
}

public sealed record UpdateOffer(ReleaseVersion Version, RemoteAsset Installer, RemoteAsset Checksums);

public sealed record UpdateSelection(UpdateSelectionKind Kind, UpdateOffer? Offer);

public static class GitHubReleaseParser
{
    public static RemoteRelease? ParseRelease(string json)
    {
        using var document = JsonDocument.Parse(json);
        return ReadRelease(document.RootElement);
    }

    public static IReadOnlyList<RemoteRelease> ParseList(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var releases = new List<RemoteRelease>();
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var release = ReadRelease(item);
            if (release is not null)
            {
                releases.Add(release);
            }
        }

        return releases;
    }

    private static RemoteRelease? ReadRelease(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (element.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True)
        {
            return null;
        }

        var tag = element.TryGetProperty("tag_name", out var tagName) ? tagName.GetString() : null;
        if (!ReleaseVersion.TryParse(tag, out var version))
        {
            return null;
        }

        var prerelease = element.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True;
        var assets = new List<RemoteAsset>();
        if (element.TryGetProperty("assets", out var assetArray) && assetArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetArray.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var assetName) ? assetName.GetString() : null;
                var url = asset.TryGetProperty("browser_download_url", out var download) ? download.GetString() : null;
                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(url))
                {
                    continue;
                }

                var size = asset.TryGetProperty("size", out var sizeValue) && sizeValue.TryGetInt64(out var parsed) ? parsed : 0;
                assets.Add(new RemoteAsset(name, url, size));
            }
        }

        return new RemoteRelease(tag ?? version.ToString(), version, prerelease, assets);
    }
}

public static class UpdateSelector
{
    public const string ChecksumAssetName = "SHA256SUMS.txt";

    public static UpdateSelection Select(RemoteRelease? release, ReleaseVersion current, string installerName)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentException.ThrowIfNullOrWhiteSpace(installerName);
        if (release is null || !release.Version.IsNewerThan(current))
        {
            return new UpdateSelection(UpdateSelectionKind.UpToDate, null);
        }

        var installer = Find(release, installerName);
        var checksums = Find(release, ChecksumAssetName);
        if (installer is null || checksums is null)
        {
            return new UpdateSelection(UpdateSelectionKind.MissingAsset, null);
        }

        return new UpdateSelection(UpdateSelectionKind.Ready, new UpdateOffer(release.Version, installer, checksums));
    }

    public static RemoteRelease? Newest(IEnumerable<RemoteRelease> releases, bool includePrerelease)
    {
        RemoteRelease? best = null;
        foreach (var release in releases)
        {
            if (release.Prerelease && !includePrerelease)
            {
                continue;
            }

            if (best is null || release.Version.IsNewerThan(best.Version))
            {
                best = release;
            }
        }

        return best;
    }

    private static RemoteAsset? Find(RemoteRelease release, string name)
    {
        foreach (var asset in release.Assets)
        {
            if (asset.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(asset.DownloadUrl))
            {
                return asset;
            }
        }

        return null;
    }
}

public sealed class GitHubReleaseClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _owner;
    private readonly string _name;
    private readonly bool _ownsClient;

    public GitHubReleaseClient(string owner, string name, string? token, HttpMessageHandler? handler = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _owner = owner;
        _name = name;
        _ownsClient = handler is null;
        _http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        _http.Timeout = TimeSpan.FromMinutes(30);
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("EliteLevel-Discfolio", "1"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        if (!string.IsNullOrWhiteSpace(token))
        {
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        }
    }

    public async Task<RemoteRelease?> LatestStableAsync(CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(Api("releases/latest"), cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return GitHubReleaseParser.ParseRelease(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
    }

    public async Task<IReadOnlyList<RemoteRelease>> RecentAsync(CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(Api("releases?per_page=20"), cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return GitHubReleaseParser.ParseList(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
    }

    public async Task DownloadAsync(string url, string destination, IProgress<int>? progress, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var temporary = destination + ".partial";
        using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength ?? 0;
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None);
        var buffer = new byte[81920];
        long readTotal = 0;
        var last = -1;
        while (true)
        {
            var read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            readTotal += read;
            if (total > 0)
            {
                var percent = (int)Math.Clamp(readTotal * 100 / total, 0, 100);
                if (percent != last)
                {
                    last = percent;
                    progress?.Report(percent);
                }
            }
        }

        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        output.Close();
        File.Move(temporary, destination, overwrite: true);
        progress?.Report(100);
    }

    public void Dispose()
    {
        if (_ownsClient)
        {
            _http.Dispose();
        }
    }

    private string Api(string path) => $"https://api.github.com/repos/{Uri.EscapeDataString(_owner)}/{Uri.EscapeDataString(_name)}/{path}";
}
