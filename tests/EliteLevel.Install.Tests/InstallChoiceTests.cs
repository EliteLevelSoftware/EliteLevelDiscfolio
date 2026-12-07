using EliteLevel.Install;

namespace EliteLevel.Install.Tests;

public class InstallChoiceTests
{
    [Fact]
    public void Just_me_is_the_default_and_does_not_need_an_administrator()
    {
        Assert.Equal(InstallAudience.CurrentUser, InstallAudienceChoice.Default);
        Assert.False(InstallAudienceChoice.RequiresAdministrator(InstallAudience.CurrentUser));
        Assert.True(InstallAudienceChoice.RequiresAdministrator(InstallAudience.AllUsers));
    }

    [Fact]
    public void Mac_choice_installs_for_the_current_user_unless_all_users_is_chosen()
    {
        var package = "/tmp/Discfolio-0.6.2-macOS-AppleSilicon.pkg";
        var justMe = InstallAudienceChoice.MacArguments(package, InstallAudience.CurrentUser);
        var everyone = InstallAudienceChoice.MacArguments(package, InstallAudience.AllUsers);

        Assert.Equal("CurrentUserHomeDirectory", InstallAudienceChoice.MacTarget(InstallAudience.CurrentUser));
        Assert.Contains("-target CurrentUserHomeDirectory", justMe, StringComparison.Ordinal);
        Assert.DoesNotContain("-target /", justMe, StringComparison.Ordinal);
        Assert.Contains("-target /", everyone, StringComparison.Ordinal);
        Assert.DoesNotContain("CurrentUserHomeDirectory", everyone, StringComparison.Ordinal);

        var home = Path.Combine("Users", "ada");
        Assert.Equal(InstallAudience.CurrentUser, InstallAudienceChoice.FromMacInstall(Path.Combine(home, "Applications", "Discfolio.app"), home));
        Assert.Equal(InstallAudience.AllUsers, InstallAudienceChoice.FromMacInstall("/Applications/Discfolio.app", home));
    }

    [Fact]
    public void Mac_package_offers_both_domains_with_the_home_directory_enabled()
    {
        var patched = InstallAudienceChoice.Distribution("""
            <?xml version="1.0"?>
            <installer-gui-script minSpecVersion="1">
              <title>Discfolio</title>
              <domains enable_localSystem="true"/>
            </installer-gui-script>
            """);

        Assert.Contains("enable_currentUserHome=\"true\"", patched, StringComparison.Ordinal);
        Assert.Contains("enable_localSystem=\"true\"", patched, StringComparison.Ordinal);
        Assert.Contains("enable_anywhere=\"false\"", patched, StringComparison.Ordinal);
        Assert.DoesNotContain("<domains enable_localSystem=\"true\"/>", patched, StringComparison.Ordinal);
    }

    [Fact]
    public void Windows_just_me_stays_in_the_user_programs_folder()
    {
        var local = Path.Combine("home", "ada", "AppData", "Local");
        var programFiles = Path.Combine("Program Files");
        Assert.Equal(
            Path.Combine(local, "Programs", "EliteLevelSoftware", "Discfolio"),
            InstallAudienceChoice.WindowsDirectory(InstallAudience.CurrentUser, local, programFiles, "Discfolio"));
        Assert.Equal(
            Path.Combine(programFiles, "EliteLevelSoftware", "Discfolio"),
            InstallAudienceChoice.WindowsDirectory(InstallAudience.AllUsers, local, programFiles, "Discfolio"));
        Assert.Equal(InstallAudience.AllUsers, InstallAudienceChoice.FromWindowsInstall(Path.Combine(programFiles, "EliteLevelSoftware", "Discfolio", "current"), programFiles));
        Assert.Equal(InstallAudience.CurrentUser, InstallAudienceChoice.FromWindowsInstall(Path.Combine(local, "Programs", "EliteLevelSoftware", "Discfolio"), programFiles));
    }
}
