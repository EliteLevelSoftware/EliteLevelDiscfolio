using EliteLevel.Paths;

namespace EliteLevel.Paths.Tests;

public class AppPathTests
{
    private static PathRoots Roots() => new()
    {
        Home = Path.Combine("home", "ada"),
        RoamingAppData = Path.Combine("home", "ada", "AppData", "Roaming"),
        LocalAppData = Path.Combine("home", "ada", "AppData", "Local"),
        Documents = Path.Combine("home", "ada", "Documents"),
        XdgConfigHome = Path.Combine("home", "ada", "cfg"),
        XdgCacheHome = Path.Combine("home", "ada", "caches"),
        XdgDataHome = Path.Combine("home", "ada", "share")
    };

    [Fact]
    public void Windows_folders_split_settings_cache_logs_and_documents()
    {
        var paths = AppPaths.For("EliteLevelSoftware", "Discfolio", DesktopPlatform.Windows, Roots());
        Assert.EndsWith(Path.Combine("AppData", "Roaming", "EliteLevelSoftware", "Discfolio"), paths.Config);
        Assert.EndsWith(Path.Combine("AppData", "Local", "EliteLevelSoftware", "Discfolio", "Cache"), paths.Cache);
        Assert.EndsWith(Path.Combine("AppData", "Local", "EliteLevelSoftware", "Discfolio", "Logs"), paths.Logs);
        Assert.EndsWith(Path.Combine("Documents", "EliteLevelSoftware", "Discfolio"), paths.Documents);
    }

    [Fact]
    public void Mac_folders_use_library_and_documents()
    {
        var paths = AppPaths.For("EliteLevelSoftware", "Discfolio", DesktopPlatform.MacOS, Roots());
        Assert.EndsWith(Path.Combine("Library", "Application Support", "EliteLevelSoftware", "Discfolio"), paths.Config);
        Assert.EndsWith(Path.Combine("Library", "Caches", "EliteLevelSoftware", "Discfolio"), paths.Cache);
        Assert.EndsWith(Path.Combine("Library", "Logs", "EliteLevelSoftware", "Discfolio"), paths.Logs);
        Assert.EndsWith(Path.Combine("Documents", "EliteLevelSoftware", "Discfolio"), paths.Documents);
    }

    [Fact]
    public void Linux_folders_honor_xdg_and_keep_logs_under_share()
    {
        var paths = AppPaths.For("EliteLevelSoftware", "Discfolio", DesktopPlatform.Linux, Roots());
        Assert.EndsWith(Path.Combine("cfg", "EliteLevelSoftware", "Discfolio"), paths.Config);
        Assert.EndsWith(Path.Combine("caches", "EliteLevelSoftware", "Discfolio"), paths.Cache);
        Assert.EndsWith(Path.Combine("share", "EliteLevelSoftware", "Discfolio", "logs"), paths.Logs);
        Assert.EndsWith(Path.Combine("Documents", "EliteLevelSoftware", "Discfolio"), paths.Documents);

        var defaults = AppPaths.For("EliteLevelSoftware", "Discfolio", DesktopPlatform.Linux, new PathRoots
        {
            Home = Path.Combine("home", "ada"),
            RoamingAppData = "roaming",
            LocalAppData = "local",
            Documents = Path.Combine("home", "ada", "Documents")
        });
        Assert.EndsWith(Path.Combine(".config", "EliteLevelSoftware", "Discfolio"), defaults.Config);
        Assert.EndsWith(Path.Combine(".cache", "EliteLevelSoftware", "Discfolio"), defaults.Cache);
        Assert.EndsWith(Path.Combine(".local", "share", "EliteLevelSoftware", "Discfolio", "logs"), defaults.Logs);
    }

    [Fact]
    public void Names_must_be_single_segments()
    {
        Assert.Throws<ArgumentException>(() => AppPaths.For("Elite/Level", "Discfolio", DesktopPlatform.Windows, Roots()));
        Assert.Throws<ArgumentException>(() => AppPaths.For("EliteLevelSoftware", "..", DesktopPlatform.Linux, Roots()));
    }
}
