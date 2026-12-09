using System.Runtime.Versioning;
using System.Diagnostics;
using System.Text.Json;
using EliteLevel.Install;

namespace EliteLevel.Installer;

public sealed class InstallerProfile
{
    public string AppName { get; init; } = "EliteLevel Discfolio";
    public string ProductName { get; init; } = "Discfolio";
    public string PackId { get; init; } = "Discfolio";
    public string Publisher { get; init; } = "Elite Level Software";
    public string CompanyFolder { get; init; } = "EliteLevelSoftware";
    public string MainExe { get; init; } = "Discfolio.exe";

    public static InstallerProfile Load()
    {
        using var stream = typeof(InstallerProfile).Assembly.GetManifestResourceStream("EliteLevel.Installer.installer.json");
        if (stream is null)
        {
            return new InstallerProfile();
        }

        return JsonSerializer.Deserialize<InstallerProfile>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? new InstallerProfile();
    }

    public string InstallDirectory() => InstallDirectory(InstallAudience.CurrentUser);

    /// <summary>The folder chosen with Change location, or the default for the audience.</summary>
    public string InstallDirectory(InstallAudience audience, string? customDirectory)
        => string.IsNullOrWhiteSpace(customDirectory) ? InstallDirectory(audience) : customDirectory;

    public string InstallDirectory(InstallAudience audience)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return InstallAudienceChoice.WindowsDirectory(audience, local, programs, PackId);
    }
}

public sealed record SetupProgress(string Status, int Percent, bool Finished, bool Failed);

public static class SetupRunner
{
    public const string SetupResourceName = "EliteLevel.Installer.Setup.exe";

    public static int Run(InstallerProfile profile, bool relaunch, int? waitForProcessId, IProgress<SetupProgress>? progress)
        => Run(profile, InstallAudience.CurrentUser, relaunch, waitForProcessId, progress);

    /// <summary>The reason the last <see cref="Run(InstallerProfile, InstallAudience, string?, bool, int?, IProgress{SetupProgress}?)"/> failed.</summary>
    public static string? LastFailure { get; private set; }

    public static int Run(InstallerProfile profile, InstallAudience audience, bool relaunch, int? waitForProcessId, IProgress<SetupProgress>? progress)
        => Run(profile, audience, null, relaunch, waitForProcessId, progress);

    /// <summary>Free space check for the chosen drive. Returns null when the install fits.</summary>
    public static string? CheckSpace(string installDirectory)
    {
        var size = SetupSize();
        if (size <= 0)
        {
            return null;
        }

        var check = InstallLocation.CheckSpace(installDirectory, InstallLocation.EstimateInstalledBytes(size));
        return check.Enough ? null : check.Message;
    }

    public static int Run(InstallerProfile profile, InstallAudience audience, string? customDirectory, bool relaunch, int? waitForProcessId, IProgress<SetupProgress>? progress)
    {
        LastFailure = null;
        if (audience == InstallAudience.AllUsers && OperatingSystem.IsWindows() && !IsAdministrator())
        {
            Elevate(relaunch, waitForProcessId, customDirectory);
            return 0;
        }

        var directory = profile.InstallDirectory(audience, customDirectory);
        var space = CheckSpace(directory);
        if (space is not null)
        {
            return Fail(progress, space, 3);
        }

        Wait(waitForProcessId);
        var custom = !string.IsNullOrWhiteSpace(customDirectory);
        var tempRoot = custom ? Path.Combine(Path.GetDirectoryName(directory) ?? directory, ".setup-temp-" + profile.PackId) : null;
        try
        {
            if (tempRoot is not null)
            {
                Directory.CreateDirectory(tempRoot);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail(progress, "Setup cannot write to " + directory + ". Choose Change location and pick a folder you can write to.", 4);
        }

        try
        {
            return RunSetup(profile, directory, tempRoot, relaunch, progress);
        }
        finally
        {
            DeleteTemp(tempRoot);
        }
    }

    private static int Fail(IProgress<SetupProgress>? progress, string message, int code)
    {
        LastFailure = message;
        progress?.Report(new SetupProgress(message, 0, true, true));
        return code;
    }

    private static void DeleteTemp(string? tempRoot)
    {
        try
        {
            if (tempRoot is not null && Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static int RunSetup(InstallerProfile profile, string directory, string? tempRoot, bool relaunch, IProgress<SetupProgress>? progress)
    {
        var setup = ExtractSetup(tempRoot);
        if (setup is null)
        {
            return Fail(progress, "This installer does not contain Velopack Setup.", 1);
        }

        Directory.CreateDirectory(directory);
        var log = Path.Combine(Path.GetTempPath(), "EliteLevelSoftware", profile.PackId + "-setup.log");
        Directory.CreateDirectory(Path.GetDirectoryName(log)!);
        progress?.Report(new SetupProgress("Installing " + profile.AppName + ".", 10, false, false));
        var start = new ProcessStartInfo
        {
            FileName = setup,
            Arguments = InstallLayout.SetupArguments(directory, log),
            UseShellExecute = false,
            CreateNoWindow = true
        };
        if (tempRoot is not null)
        {
            // Keep Setup's own scratch files on the chosen drive, so a full C: does not stop an install to another drive.
            start.Environment["TEMP"] = tempRoot;
            start.Environment["TMP"] = tempRoot;
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Velopack Setup did not start.");
        var timer = new System.Timers.Timer(400);
        timer.Elapsed += (_, _) => progress?.Report(new SetupProgress(LastLogLine(log) ?? "Installing " + profile.AppName + ".", 60, false, false));
        timer.Start();
        process.WaitForExit();
        timer.Stop();
        if (process.ExitCode != 0)
        {
            var reason = LastLogLine(log) ?? "Setup stopped.";
            if (InstallLocation.IsDiskSpaceFailure(reason))
            {
                reason += " Choose Change location to install on another drive.";
            }

            LastFailure = reason;
            progress?.Report(new SetupProgress(reason, 100, true, true));
            return process.ExitCode;
        }

        if (relaunch)
        {
            var exe = Path.Combine(directory, "current", profile.MainExe);
            if (File.Exists(exe))
            {
                Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true });
            }
        }

        progress?.Report(new SetupProgress(profile.AppName + " is installed.", 100, true, false));
        return 0;
    }

    /// <summary>Size of the embedded Velopack Setup in bytes, or 0 when this build has none.</summary>
    public static long SetupSize()
    {
        using var stream = typeof(SetupRunner).Assembly.GetManifestResourceStream(SetupResourceName);
        return stream?.Length ?? 0;
    }

    public static string? ExtractSetup(string? tempRoot = null)
    {
        using var stream = typeof(SetupRunner).Assembly.GetManifestResourceStream(SetupResourceName);
        if (stream is null)
        {
            return null;
        }

        var directory = Path.Combine(tempRoot ?? Path.GetTempPath(), "EliteLevelSoftware", "installer");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "Setup.exe");
        using var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.CopyTo(output);
        return path;
    }

    private static void Elevate(bool relaunch, int? waitForProcessId, string? customDirectory)
    {
        var arguments = "--silent --all-users";
        if (!string.IsNullOrWhiteSpace(customDirectory))
        {
            arguments += " --install-dir " + InstallLayout.Quote(customDirectory);
        }

        if (relaunch)
        {
            arguments += " --relaunch";
        }

        if (waitForProcessId is int pid)
        {
            arguments += " --wait-pid " + pid.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = Environment.ProcessPath,
            Arguments = arguments,
            UseShellExecute = true,
            Verb = "runas"
        });
    }

    [SupportedOSPlatform("windows")]
    private static bool IsAdministrator()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        var principal = new System.Security.Principal.WindowsPrincipal(identity);
        return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    private static void Wait(int? processId)
    {
        if (processId is not int id)
        {
            return;
        }

        try
        {
            using var process = Process.GetProcessById(id);
            if (!process.HasExited)
            {
                process.WaitForExit(30_000);
            }
        }
        catch (ArgumentException)
        {
        }
    }

    private static string? LastLogLine(string log)
    {
        try
        {
            if (!File.Exists(log))
            {
                return null;
            }

            string? last = null;
            foreach (var line in File.ReadLines(log))
            {
                if (line.Contains("[INFO]", StringComparison.Ordinal) || line.Contains("[ERROR]", StringComparison.Ordinal))
                {
                    last = line;
                }
            }

            if (last is null)
            {
                return null;
            }

            var marker = last.LastIndexOf("] ", StringComparison.Ordinal);
            return marker >= 0 && marker + 2 < last.Length ? last[(marker + 2)..] : last;
        }
        catch (IOException)
        {
            return null;
        }
    }
}
