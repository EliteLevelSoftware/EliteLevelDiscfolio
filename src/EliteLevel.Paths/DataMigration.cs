using System.Text.Json;

namespace EliteLevel.Paths;

public enum MigrationStatus
{
    SourceMissing,
    AlreadyMigrated,
    Migrated
}

public sealed record MigrationResult(MigrationStatus Status, string Destination, int FilesCopied, string? MarkerPath);

/// <summary>
/// Copies data into a new folder and writes a marker. The source is left in place.
/// A second call sees the marker and copies nothing. The marker is written only after the copy finishes,
/// so a failed copy can be run again.
/// </summary>
public static class DataMigration
{
    public const string MarkerFileName = ".elitelevel-migrated.json";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static MigrationResult MigrateDirectory(string sourceDirectory, string destinationDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationDirectory);
        var source = Path.GetFullPath(sourceDirectory);
        var destination = Path.GetFullPath(destinationDirectory);
        var marker = Path.Combine(destination, MarkerFileName);
        if (File.Exists(marker))
        {
            return new MigrationResult(MigrationStatus.AlreadyMigrated, destination, 0, marker);
        }

        if (!Directory.Exists(source))
        {
            return new MigrationResult(MigrationStatus.SourceMissing, destination, 0, null);
        }

        RejectNested(source, destination);
        var copied = CopyChildren(source, destination);
        WriteMarker(marker, source);
        return new MigrationResult(MigrationStatus.Migrated, destination, copied, marker);
    }

    public static MigrationResult MigrateFile(string sourceFile, string destinationFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFile);
        var source = Path.GetFullPath(sourceFile);
        var destination = Path.GetFullPath(destinationFile);
        var marker = Path.Combine(Path.GetDirectoryName(destination)!, MarkerNameForFile(destination));
        if (File.Exists(marker))
        {
            return new MigrationResult(MigrationStatus.AlreadyMigrated, destination, 0, marker);
        }

        if (!File.Exists(source))
        {
            return new MigrationResult(MigrationStatus.SourceMissing, destination, 0, null);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        CopyFileShared(source, destination);
        WriteMarker(marker, source);
        return new MigrationResult(MigrationStatus.Migrated, destination, 1, marker);
    }

    public static string MarkerNameForFile(string destinationFile)
        => ".elitelevel-migrated." + Path.GetFileName(destinationFile) + ".json";

    private static int CopyChildren(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        var copied = 0;
        foreach (var file in Directory.EnumerateFiles(source))
        {
            if (Path.GetFileName(file).StartsWith(".elitelevel-migrated", StringComparison.Ordinal))
            {
                continue;
            }

            if (File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))
            {
                continue;
            }

            CopyFileShared(file, Path.Combine(destination, Path.GetFileName(file)));
            copied++;
        }

        foreach (var directory in Directory.EnumerateDirectories(source))
        {
            var name = Path.GetFileName(directory);
            var resolved = Path.GetFullPath(directory);
            if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint)
                && !IsUnder(resolved, source))
            {
                continue;
            }

            copied += CopyChildren(directory, Path.Combine(destination, name));
        }

        return copied;
    }

    private static void CopyFileShared(string source, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None);
        input.CopyTo(output);
    }

    private static void WriteMarker(string marker, string source)
    {
        var payload = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["source"] = source,
            ["utc"] = DateTime.UtcNow.ToString("O")
        }, Json);
        var temporary = marker + ".tmp";
        File.WriteAllText(temporary, payload);
        File.Move(temporary, marker, overwrite: true);
    }

    private static void RejectNested(string source, string destination)
    {
        if (PathsEqual(source, destination) || IsUnder(destination, source) || IsUnder(source, destination))
        {
            throw new IOException("The destination must not be the source or inside it.");
        }
    }

    private static bool PathsEqual(string left, string right)
        => string.Equals(Trim(left), Trim(right), Comparison());

    private static bool IsUnder(string path, string root)
    {
        var full = Trim(path);
        var parent = Trim(root) + Path.DirectorySeparatorChar;
        return full.StartsWith(parent, Comparison());
    }

    private static string Trim(string path)
        => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    private static StringComparison Comparison()
        => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
}
