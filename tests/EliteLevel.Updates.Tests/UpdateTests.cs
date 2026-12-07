using EliteLevel.Updates;

namespace EliteLevel.Updates.Tests;

public class UpdateTests
{
    [Fact]
    public void Versions_compare_stable_and_prerelease()
    {
        var current = ReleaseVersion.Parse("v0.6.2");
        Assert.True(ReleaseVersion.Parse("0.6.3").IsNewerThan(current));
        Assert.True(ReleaseVersion.Parse("0.6.3-beta.1").IsNewerThan(current));
        Assert.False(ReleaseVersion.Parse("0.6.2").IsNewerThan(current));
        Assert.True(ReleaseVersion.Parse("0.6.3").IsNewerThan(ReleaseVersion.Parse("0.6.3-beta.2")));
        Assert.Equal("0.6.3-beta.1", ReleaseVersion.Parse("v0.6.3-beta.1+sha").ToString());
    }

    [Fact]
    public void Checksums_match_the_file_named_in_the_list()
    {
        var path = Path.Combine(Path.GetTempPath(), "elitelevel-sum-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(path, "installer");
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        var text = hash + "  Discfolio-0.6.3-Windows-Setup.exe\n" + new string('a', 64) + "  other.bin\n";
        Assert.True(ChecksumFile.TryGetHash(text, "Discfolio-0.6.3-Windows-Setup.exe", out var found));
        Assert.Equal(hash, found);
        Assert.True(ChecksumFile.Matches(path, found));
        Assert.False(ChecksumFile.Matches(path, new string('b', 64)));
        File.Delete(path);
    }

    [Fact]
    public void A_newer_release_needs_the_installer_and_the_checksum_file()
    {
        var json = """
        {
          "tag_name": "v0.6.3",
          "prerelease": false,
          "assets": [
            {"name": "Discfolio-0.6.3-Windows-Setup.exe", "browser_download_url": "https://example.test/setup", "size": 4},
            {"name": "SHA256SUMS.txt", "browser_download_url": "https://example.test/sums", "size": 2}
          ]
        }
        """;
        var release = GitHubReleaseParser.ParseRelease(json);
        var ready = UpdateSelector.Select(release, ReleaseVersion.Parse("0.6.2"), "Discfolio-0.6.3-Windows-Setup.exe");
        Assert.Equal(UpdateSelectionKind.Ready, ready.Kind);
        Assert.Equal("https://example.test/setup", ready.Offer!.Installer.DownloadUrl);

        var same = UpdateSelector.Select(release, ReleaseVersion.Parse("0.6.3"), "Discfolio-0.6.3-Windows-Setup.exe");
        Assert.Equal(UpdateSelectionKind.UpToDate, same.Kind);

        var missing = UpdateSelector.Select(release, ReleaseVersion.Parse("0.6.2"), "Discfolio-0.6.3-Linux-x64.AppImage");
        Assert.Equal(UpdateSelectionKind.MissingAsset, missing.Kind);
    }

    [Fact]
    public void Prerelease_selection_keeps_the_newest_tagged_release()
    {
        var list = GitHubReleaseParser.ParseList("""
        [
          {"tag_name": "v0.6.2", "prerelease": false, "assets": []},
          {"tag_name": "v0.6.4-beta.1", "prerelease": true, "assets": []},
          {"tag_name": "v0.6.3", "prerelease": false, "draft": true, "assets": []}
        ]
        """);
        Assert.Equal("0.6.2", UpdateSelector.Newest(list, includePrerelease: false)!.Version.ToString());
        Assert.Equal("0.6.4-beta.1", UpdateSelector.Newest(list, includePrerelease: true)!.Version.ToString());
    }
}
