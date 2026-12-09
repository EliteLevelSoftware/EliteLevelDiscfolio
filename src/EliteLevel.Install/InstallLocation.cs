namespace EliteLevel.Install;

/// <summary>Free space on the drive an install will use, checked before Setup starts.</summary>
public sealed record SpaceCheck(bool Enough, string Drive, long FreeBytes, long RequiredBytes)
{
    public string Message => Enough
        ? ""
        : "There is not enough space on " + Drive + ". " + InstallLocation.FormatSize(RequiredBytes)
          + " is needed and " + InstallLocation.FormatSize(FreeBytes) + " is free. Choose Change location to install on another drive.";
}

/// <summary>
/// Where Elite Level Setup installs. The default stays under %LocalAppData%\Programs\EliteLevelSoftware (Just me)
/// or %ProgramFiles%\EliteLevelSoftware (All users). A custom location is a folder the user picks; the app goes in
/// <c>&lt;folder&gt;\EliteLevelSoftware\&lt;App&gt;</c>, so the chosen folder never holds anything else of ours and an
/// uninstall removes only that subfolder.
/// </summary>
public static class InstallLocation
{
    /// <summary>The installed size is about this much larger than the installer, which carries the compressed package.</summary>
    public const double InstalledToInstallerRatio = 1.4;

    public static string ForRoot(string chosenFolder, string application)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chosenFolder);
        ArgumentException.ThrowIfNullOrWhiteSpace(application);
        var root = InstallLayout.Normalize(chosenFolder);
        var leaf = Path.GetFileName(root);
        return string.Equals(leaf, InstallLayout.CompanyFolder, InstallLayout.Comparison())
            ? Path.Combine(root, application)
            : Path.Combine(root, InstallLayout.CompanyFolder, application);
    }

    /// <summary>Returns an error for a folder that cannot hold an install, or null when it can.</summary>
    public static string? Validate(string? chosenFolder)
    {
        if (string.IsNullOrWhiteSpace(chosenFolder))
        {
            return "Choose a folder.";
        }

        if (chosenFolder.StartsWith(@"\\", StringComparison.Ordinal) || !Path.IsPathRooted(chosenFolder))
        {
            return "Choose a folder on a drive in this computer.";
        }

        string root;
        try
        {
            root = Path.GetPathRoot(Path.GetFullPath(chosenFolder)) ?? "";
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return "That folder name is not valid.";
        }

        if (OperatingSystem.IsWindows())
        {
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrEmpty(windows) && InstallLayout.IsUnder(Path.GetFullPath(chosenFolder), windows))
            {
                return "Choose a folder outside the Windows folder.";
            }
        }

        return root.Length == 0 ? "Choose a folder on a drive in this computer." : null;
    }

    public static SpaceCheck CheckSpace(string installDirectory, long requiredBytes)
    {
        var drive = Path.GetPathRoot(InstallLayout.Normalize(installDirectory)) ?? installDirectory;
        long free;
        try
        {
            free = new DriveInfo(drive).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            free = long.MaxValue;
        }

        return Evaluate(drive, free, requiredBytes);
    }

    public static SpaceCheck Evaluate(string drive, long freeBytes, long requiredBytes)
        => new(freeBytes >= requiredBytes, drive, freeBytes, requiredBytes);

    public static long EstimateInstalledBytes(long installerBytes)
        => (long)(installerBytes * InstalledToInstallerRatio);

    public static string FormatSize(long bytes)
    {
        if (bytes >= 1L << 30)
        {
            return (bytes / (double)(1L << 30)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB";
        }

        return (bytes / (double)(1L << 20)).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
    }

    /// <summary>True when Velopack Setup stopped because the drive was full.</summary>
    public static bool IsDiskSpaceFailure(string? message)
        => message is not null && message.Contains("disk space", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The folder an update must install into. A default install, and the old %LocalAppData%\&lt;App&gt; layout, return null
    /// because Setup already knows those. A custom install returns its own folder so the update stays on that drive.
    /// </summary>
    public static string? CustomDirectoryFromBase(string baseDirectory, string localAppData, string programFiles)
    {
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            return null;
        }

        var current = InstallLayout.Normalize(baseDirectory);
        var leaf = Path.GetFileName(current);
        var installDirectory = Path.GetDirectoryName(current);
        if (!string.Equals(leaf, "current", InstallLayout.Comparison()) || installDirectory is null
            || !File.Exists(Path.Combine(installDirectory, "Update.exe")))
        {
            return null;
        }

        var comparison = InstallLayout.Comparison();
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            var local = InstallLayout.Normalize(localAppData);
            var parent = Path.GetDirectoryName(installDirectory);
            if (parent is not null && string.Equals(parent, local, comparison))
            {
                return null;
            }

            if (InstallLayout.IsUnder(installDirectory, Path.Combine(local, "Programs", InstallLayout.CompanyFolder)))
            {
                return null;
            }
        }

        if (!string.IsNullOrWhiteSpace(programFiles)
            && InstallLayout.IsUnder(installDirectory, Path.Combine(InstallLayout.Normalize(programFiles), InstallLayout.CompanyFolder)))
        {
            return null;
        }

        return installDirectory;
    }
}
