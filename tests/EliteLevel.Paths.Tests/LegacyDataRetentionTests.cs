using EliteLevel.Paths;

namespace EliteLevel.Paths.Tests;

public class LegacyDataRetentionTests
{
    [Fact]
    public void Previous_data_is_deleted_on_the_third_launch_and_logged()
    {
        var root = Path.Combine(Path.GetTempPath(), "elitelevel-keep", Guid.NewGuid().ToString("N"));
        var legacy = Path.Combine(root, "EliteLevel", "Discfolio");
        var logs = Path.Combine(root, "logs");
        Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(legacy, "settings.json"), "kept");
        var state = Path.Combine(logs, LegacyDataRetention.StateFileName);
        var log = Path.Combine(logs, "install-relocation.log");

        var first = LegacyDataRetention.NoteLaunch(state, legacy, legacy, log);
        var second = LegacyDataRetention.NoteLaunch(state, legacy, legacy, log);
        Assert.Equal(1, first.Launches);
        Assert.False(first.Deleted);
        Assert.Equal(2, second.Launches);
        Assert.False(second.Deleted);
        Assert.True(File.Exists(Path.Combine(legacy, "settings.json")));

        var third = LegacyDataRetention.NoteLaunch(state, legacy, legacy, log);
        Assert.Equal(3, third.Launches);
        Assert.True(third.Deleted);
        Assert.False(Directory.Exists(legacy));
        Assert.Contains("after 3 launches", File.ReadAllText(log), StringComparison.Ordinal);
    }

    [Fact]
    public void A_folder_that_is_not_the_legacy_data_folder_is_left_alone()
    {
        var root = Path.Combine(Path.GetTempPath(), "elitelevel-keep", Guid.NewGuid().ToString("N"));
        var allowed = Path.Combine(root, "EliteLevel", "Discfolio");
        var other = Path.Combine(root, "elsewhere");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "settings.json"), "stay");
        var state = Path.Combine(root, "state.json");
        var log = Path.Combine(root, "install-relocation.log");

        LegacyDataRetention.NoteLaunch(state, other, allowed, log);
        LegacyDataRetention.NoteLaunch(state, other, allowed, log);
        var third = LegacyDataRetention.NoteLaunch(state, other, allowed, log);

        Assert.Equal(3, third.Launches);
        Assert.False(third.Deleted);
        Assert.True(File.Exists(Path.Combine(other, "settings.json")));
        Assert.False(File.Exists(log));
    }
}
