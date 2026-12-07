namespace EliteLevel.Install;

public static class InstallLayout
{
    public const string CompanyFolder = "EliteLevelSoftware";
    public const string Publisher = "Elite Level Software";
    public const string StartMenuFolder = "Elite Level Software";
    public const string UninstallRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

    public static string ProgramDirectory(string localAppData, string application)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localAppData);
        ValidateSegment(application);
        return Path.Combine(localAppData, "Programs", CompanyFolder, application);
    }

    public static string LegacyVelopackDirectory(string localAppData, string packId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localAppData);
        ValidateSegment(packId);
        return Path.Combine(localAppData, packId);
    }

    /// <summary>Arguments passed to Velopack Setup.exe. The legacy updater is never uninstalled.</summary>
    public static string SetupArguments(string installDirectory, string logFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(logFile);
        return "--installto " + Quote(installDirectory) + " --silent --verbose --log " + Quote(logFile);
    }

    public static string Quote(string value) => "\"" + value + "\"";

    public static bool CanDeleteLegacy(string legacyRoot, string newRoot, string localAppData, string packId)
    {
        var expected = Normalize(LegacyVelopackDirectory(localAppData, packId));
        var legacy = Normalize(legacyRoot);
        var destination = Normalize(newRoot);
        if (!string.Equals(legacy, expected, Comparison()))
        {
            return false;
        }

        if (string.Equals(legacy, destination, Comparison()))
        {
            return false;
        }

        if (IsUnder(destination, legacy) || IsUnder(legacy, destination))
        {
            return false;
        }

        var parent = Path.GetDirectoryName(legacy);
        return parent is not null && string.Equals(Normalize(parent), Normalize(localAppData), Comparison());
    }

    public static string ReplaceRoot(string value, string legacyRoot, string newRoot)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var legacy = Normalize(legacyRoot);
        var destination = Normalize(newRoot);
        var comparison = Comparison();
        var builder = new System.Text.StringBuilder();
        var index = 0;
        while (index < value.Length)
        {
            var found = value.IndexOf(legacy, index, comparison);
            if (found < 0)
            {
                builder.Append(value.AsSpan(index));
                break;
            }

            var end = found + legacy.Length;
            var boundary = end >= value.Length || value[end] is '\\' or '/' or '"' or ' ';
            builder.Append(value.AsSpan(index, found - index));
            builder.Append(boundary ? destination : value.AsSpan(found, legacy.Length));
            index = end;
        }

        return builder.ToString();
    }

    public static string Normalize(string path)
        => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    public static bool IsUnder(string path, string root)
    {
        var full = Normalize(path);
        var parent = Normalize(root) + Path.DirectorySeparatorChar;
        return full.StartsWith(parent, Comparison());
    }

    public static StringComparison Comparison()
        => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static void ValidateSegment(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (value.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]) >= 0)
        {
            throw new ArgumentException("The name must be a single path segment.", nameof(value));
        }
    }
}
