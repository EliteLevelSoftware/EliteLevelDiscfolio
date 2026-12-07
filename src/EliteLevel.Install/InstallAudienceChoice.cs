namespace EliteLevel.Install;

/// <summary>Who the installer is for. Just me is the default and does not need an administrator.</summary>
public enum InstallAudience
{
    CurrentUser,
    AllUsers
}

public static class InstallAudienceChoice
{
    public const string JustMe = "Just me";
    public const string Everyone = "All users";

    public static InstallAudience Default => InstallAudience.CurrentUser;

    public static bool RequiresAdministrator(InstallAudience audience) => audience == InstallAudience.AllUsers;

    public static string WindowsDirectory(InstallAudience audience, string localAppData, string programFiles, string application)
    {
        if (audience == InstallAudience.CurrentUser)
        {
            return InstallLayout.ProgramDirectory(localAppData, application);
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(programFiles);
        return Path.Combine(programFiles, InstallLayout.CompanyFolder, application);
    }

    /// <summary>Argument for <c>installer -target</c>. Just me stays in the home directory.</summary>
    public static string MacTarget(InstallAudience audience)
        => audience == InstallAudience.CurrentUser ? "CurrentUserHomeDirectory" : "/";

    public static string MacArguments(string packagePath, InstallAudience audience)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packagePath);
        return "-pkg " + InstallLayout.Quote(packagePath) + " -target " + MacTarget(audience);
    }

    public static InstallAudience FromWindowsInstall(string appPath, string programFiles)
    {
        if (string.IsNullOrWhiteSpace(programFiles))
        {
            return InstallAudience.CurrentUser;
        }

        var root = InstallLayout.Normalize(programFiles) + Path.DirectorySeparatorChar;
        var full = InstallLayout.Normalize(appPath);
        return full.StartsWith(root, InstallLayout.Comparison()) ? InstallAudience.AllUsers : InstallAudience.CurrentUser;
    }

    public static InstallAudience FromMacInstall(string appPath, string homeDirectory)
    {
        if (string.IsNullOrWhiteSpace(homeDirectory))
        {
            return InstallAudience.AllUsers;
        }

        var home = InstallLayout.Normalize(homeDirectory) + Path.DirectorySeparatorChar;
        var full = InstallLayout.Normalize(appPath);
        return full.StartsWith(home, InstallLayout.Comparison()) ? InstallAudience.CurrentUser : InstallAudience.AllUsers;
    }

    /// <summary>
    /// Distribution XML so Installer.app offers Just me and All users.
    /// Just me is listed as the current-user home domain and does not require root.
    /// </summary>
    public static string Distribution(string existingXml)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(existingXml);
        const string domains = "<domains enable_anywhere=\"false\" enable_currentUserHome=\"true\" enable_localSystem=\"true\"/>";
        if (existingXml.Contains("<domains", StringComparison.Ordinal))
        {
            return System.Text.RegularExpressions.Regex.Replace(existingXml, "<domains\\b[^>]*/>", domains);
        }

        var open = existingXml.IndexOf('>');
        if (open < 0)
        {
            throw new InvalidOperationException("The package distribution is not XML.");
        }

        return existingXml.Insert(open + 1, "\n  " + domains);
    }
}
