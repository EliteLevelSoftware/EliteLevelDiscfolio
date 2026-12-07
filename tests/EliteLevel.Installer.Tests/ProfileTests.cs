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
}
