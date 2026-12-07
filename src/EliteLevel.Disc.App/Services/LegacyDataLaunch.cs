using EliteLevel.Paths;

namespace EliteLevel.Disc.App.Services;

public static class LegacyDataLaunch
{
    public static void Note()
    {
        var legacyInstall = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Discfolio");
        var baseDir = AppContext.BaseDirectory;
        if (OperatingSystem.IsWindows()
            && Directory.Exists(legacyInstall)
            && baseDir.StartsWith(Path.GetFullPath(legacyInstall) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var legacy = DiscfolioData.LegacyDirectory();
        var marker = Path.Combine(
            DiscfolioData.Locations.Config,
            DataMigration.MarkerNameForFile("settings.json"));
        var cacheMarker = Path.Combine(DiscfolioData.Locations.Cache, DataMigration.MarkerFileName);
        if (!File.Exists(marker) && !File.Exists(cacheMarker))
        {
            return;
        }

        LegacyDataRetention.NoteLaunch(
            Path.Combine(DiscfolioData.Locations.Logs, LegacyDataRetention.StateFileName),
            legacy,
            legacy,
            Path.Combine(DiscfolioData.Locations.Logs, "install-relocation.log"));
    }
}
