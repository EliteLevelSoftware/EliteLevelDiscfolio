using EliteLevel.Paths;

namespace EliteLevel.Disc.App.Services;

/// <summary>Discfolio's folders, and the one-time copy out of the previous data folder.</summary>
public static class DiscfolioData
{
    public const string Company = "EliteLevelSoftware";
    public const string Application = "Discfolio";

    public static AppLocations Locations { get; } = AppPaths.For(Company, Application);

    public static string LegacyDirectory()
    {
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(roaming, "EliteLevel", Application);
    }

    public static void MigrateLegacy() => Migrate(LegacyDirectory(), Locations);

    public static void Migrate(string legacyDirectory, AppLocations locations)
    {
        DataMigration.MigrateFile(
            Path.Combine(legacyDirectory, "settings.json"),
            Path.Combine(locations.Config, "settings.json"));
        DataMigration.MigrateDirectory(Path.Combine(legacyDirectory, "cache"), locations.Cache);
        DataMigration.MigrateDirectory(Path.Combine(legacyDirectory, "logs"), locations.Logs);
        if (!Directory.Exists(legacyDirectory))
        {
            return;
        }

        foreach (var log in Directory.EnumerateFiles(legacyDirectory, "*.log"))
        {
            DataMigration.MigrateFile(log, Path.Combine(locations.Logs, Path.GetFileName(log)));
        }
    }
}
