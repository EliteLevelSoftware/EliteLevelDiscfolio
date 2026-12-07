using EliteLevel.Paths;

namespace EliteLevel.Paths.Tests;

public class DataMigrationTests
{
    [Fact]
    public void Copy_writes_a_marker_and_leaves_the_source()
    {
        var root = Temp();
        var source = Path.Combine(root, "old");
        var destination = Path.Combine(root, "new");
        Directory.CreateDirectory(Path.Combine(source, "cache"));
        File.WriteAllText(Path.Combine(source, "settings.json"), "{\"ready\":true}");
        File.WriteAllText(Path.Combine(source, "cache", "icon.png"), "png");

        var first = DataMigration.MigrateDirectory(source, destination);
        var second = DataMigration.MigrateDirectory(source, destination);

        Assert.Equal(MigrationStatus.Migrated, first.Status);
        Assert.Equal(2, first.FilesCopied);
        Assert.Equal(MigrationStatus.AlreadyMigrated, second.Status);
        Assert.Equal(0, second.FilesCopied);
        Assert.Equal("{\"ready\":true}", File.ReadAllText(Path.Combine(destination, "settings.json")));
        Assert.Equal("png", File.ReadAllText(Path.Combine(destination, "cache", "icon.png")));
        Assert.True(File.Exists(Path.Combine(source, "settings.json")));
        Assert.True(File.Exists(first.MarkerPath));
    }

    [Fact]
    public void A_missing_source_does_not_write_a_marker()
    {
        var destination = Path.Combine(Temp(), "new");
        var result = DataMigration.MigrateFile(Path.Combine(Temp(), "missing.json"), Path.Combine(destination, "settings.json"));
        Assert.Equal(MigrationStatus.SourceMissing, result.Status);
        Assert.False(Directory.Exists(destination));
    }

    [Fact]
    public void A_file_is_copied_once()
    {
        var root = Temp();
        var source = Path.Combine(root, "notes.log");
        File.WriteAllText(source, "hello");
        var destination = Path.Combine(root, "logs", "notes.log");
        var first = DataMigration.MigrateFile(source, destination);
        File.WriteAllText(source, "changed");
        var second = DataMigration.MigrateFile(source, destination);
        Assert.Equal(MigrationStatus.Migrated, first.Status);
        Assert.Equal(MigrationStatus.AlreadyMigrated, second.Status);
        Assert.Equal("hello", File.ReadAllText(destination));
        Assert.Equal("changed", File.ReadAllText(source));
    }

    [Fact]
    public void An_interrupted_copy_can_be_repeated()
    {
        var root = Temp();
        var source = Path.Combine(root, "old");
        var destination = Path.Combine(root, "new");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "a.txt"), "a");
        File.WriteAllText(Path.Combine(source, "b.txt"), "b");
        Directory.CreateDirectory(destination);
        File.WriteAllText(Path.Combine(destination, "a.txt"), "partial");

        var result = DataMigration.MigrateDirectory(source, destination);
        Assert.Equal(MigrationStatus.Migrated, result.Status);
        Assert.Equal("a", File.ReadAllText(Path.Combine(destination, "a.txt")));
        Assert.Equal("b", File.ReadAllText(Path.Combine(destination, "b.txt")));
    }

    private static string Temp()
    {
        var path = Path.Combine(Path.GetTempPath(), "elitelevel-paths", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
