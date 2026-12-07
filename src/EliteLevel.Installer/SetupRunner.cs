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

    public static int Run(InstallerProfile profile, InstallAudience audience, bool relaunch, int? waitForProcessId, IProgress<SetupProgress>? progress)
    {
        if (audience == InstallAudience.AllUsers && OperatingSystem.IsWindows() && !IsAdministrator())
        {
            Elevate(relaunch, waitForProcessId);
            return 0;
        }

        var setup = ExtractSetup();
        if (setup is null)
        {
            progress?.Report(new SetupProgress("This installer does not contain Velopack Setup.", 0, true, true));
            return 1;
        }

        Wait(waitForProcessId);
        var directory = profile.InstallDirectory(audience);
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
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Velopack Setup did not start.");
        var timer = new System.Timers.Timer(400);
        timer.Elapsed += (_, _) => progress?.Report(new SetupProgress(LastLogLine(log) ?? "Installing " + profile.AppName + ".", 60, false, false));
        timer.Start();
        process.WaitForExit();
        timer.Stop();
        if (process.ExitCode != 0)
        {
            progress?.Report(new SetupProgress(LastLogLine(log) ?? "Setup stopped.", 100, true, true));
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

    public static string? ExtractSetup()
    {
        using var stream = typeof(SetupRunner).Assembly.GetManifestResourceStream(SetupResourceName);
        if (stream is null)
        {
            return null;
        }

        var directory = Path.Combine(Path.GetTempPath(), "EliteLevelSoftware", "installer");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "Setup.exe");
        using var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.CopyTo(output);
        return path;
    }

    private static void Elevate(bool relaunch, int? waitForProcessId)
    {
        var arguments = "--silent --all-users";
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
