using EliteLevel.Install;

namespace EliteLevel.Install.Tests;

public class InstallLayoutTests
{
    [Fact]
    public void Program_directory_is_under_Programs()
    {
        var local = Path.Combine("home", "ada", "AppData", "Local");
        var program = InstallLayout.ProgramDirectory(local, "Discfolio");
        Assert.Equal(Path.Combine(local, "Programs", "EliteLevelSoftware", "Discfolio"), program);
        Assert.Equal(Path.Combine(local, "Discfolio"), InstallLayout.LegacyVelopackDirectory(local, "Discfolio"));
    }

    [Fact]
    public void Setup_arguments_install_silently_and_do_not_uninstall()
    {
        var arguments = InstallLayout.SetupArguments(Path.Combine("dest", "Discfolio"), Path.Combine("logs", "setup.log"));
        Assert.Contains("--installto", arguments, StringComparison.Ordinal);
        Assert.Contains("--silent", arguments, StringComparison.Ordinal);
        Assert.DoesNotContain("--uninstall", arguments, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_the_legacy_folder_itself_can_be_deleted()
    {
        var root = Path.Combine(Path.GetTempPath(), "elitelevel-layout", Guid.NewGuid().ToString("N"));
        var local = Path.Combine(root, "Local");
        var legacy = InstallLayout.LegacyVelopackDirectory(local, "Discfolio");
        var destination = InstallLayout.ProgramDirectory(local, "Discfolio");
        Assert.True(InstallLayout.CanDeleteLegacy(legacy, destination, local, "Discfolio"));
        Assert.False(InstallLayout.CanDeleteLegacy(local, destination, local, "Discfolio"));
        Assert.False(InstallLayout.CanDeleteLegacy(destination, destination, local, "Discfolio"));
        Assert.False(InstallLayout.CanDeleteLegacy(Path.Combine(local, "Discfolio-old"), destination, local, "Discfolio"));
    }

    [Fact]
    public void Registry_values_are_rewritten_onto_the_new_root()
    {
        var local = Path.Combine(Path.GetTempPath(), "elitelevel-reg", Guid.NewGuid().ToString("N"));
        var legacy = InstallLayout.LegacyVelopackDirectory(local, "Discfolio");
        var destination = InstallLayout.ProgramDirectory(local, "Discfolio");
        var value = "\"" + Path.Combine(legacy, "Update.exe") + "\" --uninstall";
        var rewritten = InstallLayout.ReplaceRoot(value, legacy, destination);
        Assert.Contains(Path.Combine(destination, "Update.exe"), rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.Combine(legacy, "Update.exe"), rewritten, StringComparison.Ordinal);
        Assert.Contains("--uninstall", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void Start_menu_root_shortcuts_move_into_the_publisher_folder()
    {
        var local = Path.Combine(Path.GetTempPath(), "elitelevel-link", Guid.NewGuid().ToString("N"));
        var legacy = InstallLayout.LegacyVelopackDirectory(local, "Discfolio");
        var destination = InstallLayout.ProgramDirectory(local, "Discfolio");
        var programs = Path.Combine(local, "Programs");
        var desktop = Path.Combine(local, "Desktop");
        var links = new[]
        {
            new ShortcutLink(Path.Combine(programs, "EliteLevel Discfolio.lnk"), Path.Combine(legacy, "current", "Discfolio.exe"), Path.Combine(legacy, "current")),
            new ShortcutLink(Path.Combine(desktop, "EliteLevel Discfolio.lnk"), Path.Combine(legacy, "current", "Discfolio.exe"), Path.Combine(legacy, "current")),
            new ShortcutLink(Path.Combine(desktop, "Other.lnk"), Path.Combine(local, "Other", "Other.exe"), Path.Combine(local, "Other"))
        };
        var changes = ShortcutPlan.Retarget(links, legacy, destination, programs, InstallLayout.StartMenuFolder);
        Assert.Equal(2, changes.Count);
        Assert.Equal(Path.Combine(programs, "Elite Level Software", "EliteLevel Discfolio.lnk"), changes[0].DestinationPath);
        Assert.Equal(Path.Combine(destination, "current", "Discfolio.exe"), changes[0].Target);
        Assert.Equal(Path.Combine(desktop, "EliteLevel Discfolio.lnk"), changes[1].DestinationPath);
    }

    [Fact]
    public void Relocation_retries_without_deleting_early_or_uninstalling()
    {
        var copying = RelocationPolicy.Plan(new RelocationSnapshot(true, false, false, true, "copying", false));
        Assert.Equal([RelocationAction.Copy, RelocationAction.Retarget, RelocationAction.Launch], copying);

        var again = RelocationPolicy.Plan(new RelocationSnapshot(true, false, true, true, "launched", false));
        Assert.Equal([RelocationAction.Retarget, RelocationAction.Launch], again);
        Assert.DoesNotContain(RelocationAction.Cleanup, again);

        var cleanup = RelocationPolicy.Plan(new RelocationSnapshot(false, true, true, true, "launched", true));
        Assert.Equal([RelocationAction.Cleanup], cleanup);

        var idle = RelocationPolicy.Plan(new RelocationSnapshot(false, true, true, false, "complete", false));
        Assert.Empty(idle);

        var request = RelocationPolicy.Launch(Path.Combine("apps", "Discfolio"), "Discfolio.exe", 42, true);
        Assert.EndsWith(Path.Combine("current", "Discfolio.exe"), request.FileName);
        Assert.Contains("--elitelevel-relocate-complete", request.Arguments, StringComparison.Ordinal);
        Assert.DoesNotContain("--uninstall", request.Arguments, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => RelocationPolicy.RejectUninstall(new ProcessRequest(
            Path.Combine("old", "Update.exe"), "--uninstall")));
    }

    [Fact]
    public void Directory_copy_keeps_the_source()
    {
        var root = Path.Combine(Path.GetTempPath(), "elitelevel-copy", Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "src");
        Directory.CreateDirectory(Path.Combine(source, "current"));
        File.WriteAllText(Path.Combine(source, "Update.exe"), "update");
        File.WriteAllText(Path.Combine(source, "current", "Discfolio.exe"), "app");
        var destination = Path.Combine(root, "dest");
        var count = DirectoryCopy.Copy(source, destination);
        Assert.Equal(2, count);
        Assert.Equal("app", File.ReadAllText(Path.Combine(destination, "current", "Discfolio.exe")));
        Assert.Equal("update", File.ReadAllText(Path.Combine(source, "Update.exe")));
    }
}
