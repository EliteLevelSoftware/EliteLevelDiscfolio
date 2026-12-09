using EliteLevel.Install;

namespace EliteLevel.Installer.Tests;

public class ProfileTests
{
    [Fact]
    public void Profile_names_Discfolio_and_the_program_folder()
    {
        var profile = InstallerProfile.Load();
        Assert.Equal("Discfolio", profile.ProductName);
        Assert.Equal("Elite Level Software", profile.Publisher);
        Assert.Equal("EliteLevelSoftware", profile.CompanyFolder);
        Assert.EndsWith(Path.Combine("Programs", "EliteLevelSoftware", "Discfolio"), profile.InstallDirectory());
    }

    [Fact]
    public void A_chosen_location_replaces_the_default_for_either_audience()
    {
        var profile = InstallerProfile.Load();
        var chosen = Path.Combine(Path.GetTempPath(), "EliteLevelSoftware", profile.PackId);
        Assert.Equal(chosen, profile.InstallDirectory(InstallAudience.CurrentUser, chosen));
        Assert.Equal(chosen, profile.InstallDirectory(InstallAudience.AllUsers, chosen));
        Assert.Equal(profile.InstallDirectory(InstallAudience.CurrentUser), profile.InstallDirectory(InstallAudience.CurrentUser, null));
    }
}
