using System.Text.Json;

namespace EliteLevel.Paths;

public sealed record LaunchCleanup(int Launches, bool Deleted);

/// <summary>
/// After settings and data have been copied, the old folder is removed on the third
/// successful launch. Earlier launches leave it in place.
/// </summary>
public static class LegacyDataRetention
{
    public const int LaunchesBeforeDelete = 3;
    public const string StateFileName = "legacy-data-launches.json";

    public static bool ShouldDelete(int launchesSoFar, bool legacyExists)
        => legacyExists && launchesSoFar + 1 >= LaunchesBeforeDelete;

    public static LaunchCleanup NoteLaunch(string stateFile, string legacyDirectory, string allowedLegacyDirectory, string logFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(logFile);
        var previous = Read(stateFile);
        var allowed = Path.GetFullPath(allowedLegacyDirectory);
        var legacy = string.IsNullOrWhiteSpace(legacyDirectory) ? "" : Path.GetFullPath(legacyDirectory);
        var safe = legacy.Length > 0
            && string.Equals(legacy, allowed, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
            && Directory.Exists(legacy);
        var launches = previous + 1;
        var delete = ShouldDelete(previous, safe);
        if (delete)
        {
            Directory.Delete(legacy, recursive: true);
            Append(logFile, "Removed the previous settings and data after 3 launches from the new location.");
        }

        Write(stateFile, launches);
        return new LaunchCleanup(launches, delete);
    }

    private static int Read(string stateFile)
    {
        try
        {
            if (!File.Exists(stateFile))
            {
                return 0;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(stateFile));
            return document.RootElement.TryGetProperty("launches", out var value) && value.TryGetInt32(out var launches)
                ? launches
                : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return 0;
        }
    }

    private static void Write(string stateFile, int launches)
    {
        var directory = Path.GetDirectoryName(stateFile);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(new Dictionary<string, int> { ["launches"] = launches });
        var temporary = stateFile + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, stateFile, overwrite: true);
    }

    private static void Append(string logFile, string message)
    {
        var directory = Path.GetDirectoryName(logFile);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.AppendAllText(logFile, DateTime.UtcNow.ToString("O") + " " + message + Environment.NewLine);
    }
}
