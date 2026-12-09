using EliteLevel.Install;

namespace EliteLevel.Install.Tests;

public class InstallLocationTests
{
    private static string Drive(string path) => Path.Combine(Path.GetTempPath(), "elitelevel-location-tests", path);

    [Fact]
    public void A_chosen_folder_gets_the_Elite_Level_Software_folder_and_the_app_inside_it()
    {
        var root = Drive("pick");
        Assert.Equal(Path.Combine(root, "EliteLevelSoftware", "Discfolio"), InstallLocation.ForRoot(root, "Discfolio"));
        Assert.Equal(Path.Combine(root, "EliteLevelSoftware", "Discfolio"), InstallLocation.ForRoot(root + Path.DirectorySeparatorChar, "Discfolio"));
    }

    [Fact]
    public void Picking_the_Elite_Level_Software_folder_itself_is_not_nested_twice()
    {
        var root = Path.Combine(Drive("pick"), "EliteLevelSoftware");
        Assert.Equal(Path.Combine(root, "Discfolio"), InstallLocation.ForRoot(root, "Discfolio"));
    }

    [Fact]
    public void Validate_rejects_empty_relative_and_network_paths()
    {
        Assert.NotNull(InstallLocation.Validate(null));
        Assert.NotNull(InstallLocation.Validate("  "));
        Assert.NotNull(InstallLocation.Validate(Path.Combine("relative", "folder")));
        Assert.NotNull(InstallLocation.Validate(@"\\server\share\apps"));
        Assert.Null(InstallLocation.Validate(Drive("ok")));
    }

    [Fact]
    public void Not_enough_space_names_the_drive_and_points_to_Change_location()
    {
        var check = InstallLocation.Evaluate(@"C:\", 78L << 20, 218L << 20);
        Assert.False(check.Enough);
        Assert.Contains(@"C:\", check.Message, StringComparison.Ordinal);
        Assert.Contains("218 MB", check.Message, StringComparison.Ordinal);
        Assert.Contains("78 MB", check.Message, StringComparison.Ordinal);
        Assert.Contains("Change location", check.Message, StringComparison.Ordinal);
        Assert.True(InstallLocation.Evaluate(@"D:\", 1L << 30, 218L << 20).Enough);
    }

    [Fact]
    public void Space_is_checked_on_the_drive_that_was_chosen()
    {
        var here = InstallLocation.CheckSpace(Path.Combine(Path.GetTempPath(), "x"), 1);
        Assert.True(here.Enough);
        Assert.False(InstallLocation.CheckSpace(Path.Combine(Path.GetTempPath(), "x"), long.MaxValue - 1).Enough);
        Assert.Equal(Path.GetPathRoot(Path.GetTempPath()), here.Drive);
    }

    [Fact]
    public void The_installed_size_is_estimated_from_the_installer_size()
    {
        Assert.Equal(1400, InstallLocation.EstimateInstalledBytes(1000));
        Assert.Equal("1.5 GB", InstallLocation.FormatSize(1610612736));
    }

    [Fact]
    public void Velopack_disk_space_errors_are_recognized()
    {
        Assert.True(InstallLocation.IsDiskSpaceFailure("Setup requires at least 218.05 MB disk space to be installed."));
        Assert.False(InstallLocation.IsDiskSpaceFailure("Access denied"));
        Assert.False(InstallLocation.IsDiskSpaceFailure(null));
    }

    [Fact]
    public void Updates_stay_in_a_custom_folder_and_leave_default_installs_alone()
    {
        var temp = Drive(Guid.NewGuid().ToString("N"));
        var local = Path.Combine(temp, "local");
        var programs = Path.Combine(temp, "programs");
        var custom = Path.Combine(temp, "D", "EliteLevelSoftware", "Discfolio");
        var standard = Path.Combine(local, "Programs", "EliteLevelSoftware", "Discfolio");
        var allUsers = Path.Combine(programs, "EliteLevelSoftware", "Discfolio");
        var legacy = Path.Combine(local, "Discfolio");
        try
        {
            foreach (var dir in new[] { custom, standard, allUsers, legacy })
            {
                Directory.CreateDirectory(Path.Combine(dir, "current"));
                File.WriteAllText(Path.Combine(dir, "Update.exe"), "");
            }

            string? Resolve(string dir) => InstallLocation.CustomDirectoryFromBase(Path.Combine(dir, "current") + Path.DirectorySeparatorChar, local, programs);
            Assert.Equal(custom, Resolve(custom));
            Assert.Null(Resolve(standard));
            Assert.Null(Resolve(allUsers));
            Assert.Null(Resolve(legacy));
            Assert.Null(InstallLocation.CustomDirectoryFromBase(Path.Combine(temp, "elsewhere") + Path.DirectorySeparatorChar, local, programs));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }
}