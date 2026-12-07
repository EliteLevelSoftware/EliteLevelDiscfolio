using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json;
using EliteLevel.Install;
using EliteLevel.Paths;
using Microsoft.Win32;

namespace EliteLevel.Disc.App.Services;

/// <summary>
/// Moves a Velopack install from %LocalAppData%\Discfolio into the program folder.
/// The old Update.exe is never started. In particular it is never started with --uninstall,
/// because the old and new installs share one Installed apps key.
/// </summary>
public static class InstallRelocation
{
    private const string PackId = "Discfolio";
    private const string MainExe = "Discfolio.exe";
    private const string StateFileName = "install-relocation.json";
    private const string LogFileName = "install-relocation.log";

    public static bool TryHandle(string[] args, out int exitCode)
    {
        exitCode = 0;
        var noUi = Has(args, "--elitelevel-no-ui");
        if (!OperatingSystem.IsWindows())
        {
            return noUi;
        }

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var legacy = InstallLayout.LegacyVelopackDirectory(local, PackId);
        var destination = InstallLayout.ProgramDirectory(local, PackId);
        var logs = DiscfolioData.Locations.Logs;
        var explicitComplete = Has(args, "--elitelevel-relocate-complete");
        if (explicitComplete)
        {
            WaitForProcess(ReadPid(args));
        }

        var baseDir = AppContext.BaseDirectory;
        var snapshot = new RelocationSnapshot(
            InstallLayout.IsUnder(baseDir, legacy),
            InstallLayout.IsUnder(baseDir, destination),
            IsComplete(destination),
            Directory.Exists(legacy),
            ReadPhase(logs),
            explicitComplete);
        var plan = RelocationPolicy.Plan(snapshot);
        if (plan.Count == 0)
        {
            return noUi;
        }

        try
        {
            if (plan.Contains(RelocationAction.Copy))
            {
                WritePhase(logs, "copying", legacy, destination);
                Log(logs, "Copying the install into " + destination + ". The legacy Update.exe is not started.");
                DirectoryCopy.Copy(legacy, destination);
            }

            if (plan.Contains(RelocationAction.Retarget))
            {
                RetargetShortcuts(legacy, destination, logs);
                RewriteRegistry(destination);
                WritePhase(logs, "copied", legacy, destination);
                Log(logs, "Shortcuts and the Installed apps entry now point at the new folder.");
            }

            if (plan.Contains(RelocationAction.Launch))
            {
                var request = RelocationPolicy.Launch(destination, MainExe, Environment.ProcessId, noUi);
                WritePhase(logs, "launched", legacy, destination);
                Log(logs, "Starting " + request.FileName + ". The legacy folder stays until that process is running.");
                Process.Start(new ProcessStartInfo
                {
                    FileName = request.FileName,
                    Arguments = request.Arguments,
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(request.FileName)
                });
                exitCode = 0;
                return true;
            }

            if (plan.Contains(RelocationAction.Cleanup))
            {
                if (!InstallLayout.CanDeleteLegacy(legacy, destination, local, PackId))
                {
                    Log(logs, "Refusing to delete " + legacy + ".");
                    exitCode = 1;
                    return true;
                }

                DeleteLegacy(legacy);
                WritePhase(logs, "complete", legacy, destination);
                Log(logs, "Removed the legacy install folder after the new install started.");
                return noUi;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Log(logs, ex.GetType().Name + ": " + ex.Message);
            exitCode = 1;
            return snapshot.RunningFromLegacy || noUi;
        }

        return noUi;
    }

    private static bool IsComplete(string destination)
        => File.Exists(Path.Combine(destination, "Update.exe"))
           && File.Exists(Path.Combine(destination, "current", MainExe));

    [SupportedOSPlatform("windows")]
    private static void RetargetShortcuts(string legacy, string destination, string logs)
    {
        var programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrEmpty(desktop))
        {
            desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        }

        var links = new List<ShortcutLink>();
        foreach (var path in EnumerateLinks(desktop, programs))
        {
            if (!TryReadShortcut(path, out var target, out var work))
            {
                continue;
            }

            links.Add(new ShortcutLink(path, target, work));
        }

        foreach (var change in ShortcutPlan.Retarget(links, legacy, destination, programs, InstallLayout.StartMenuFolder))
        {
            SaveShortcut(change.DestinationPath, change.Target, change.WorkingDirectory);
            if (!string.Equals(Path.GetFullPath(change.SourcePath), Path.GetFullPath(change.DestinationPath), StringComparison.OrdinalIgnoreCase)
                && File.Exists(change.SourcePath))
            {
                File.Delete(change.SourcePath);
            }

            Log(logs, "Shortcut " + change.DestinationPath);
        }
    }

    private static IEnumerable<string> EnumerateLinks(string desktop, string programs)
    {
        foreach (var root in new[] { desktop, programs })
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*.lnk"))
            {
                yield return file;
            }
        }

        if (string.IsNullOrEmpty(programs) || !Directory.Exists(programs))
        {
            yield break;
        }

        foreach (var directory in Directory.EnumerateDirectories(programs))
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*.lnk"))
            {
                yield return file;
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private static void RewriteRegistry(string destination)
    {
        var update = Path.Combine(destination, "Update.exe");
        var exe = Path.Combine(destination, "current", MainExe);
        using var key = Registry.CurrentUser.CreateSubKey(InstallLayout.UninstallRegistryPath + "\\" + PackId);
        key.SetValue("DisplayName", "EliteLevel Discfolio");
        key.SetValue("Publisher", InstallLayout.Publisher);
        key.SetValue("InstallLocation", destination);
        key.SetValue("DisplayIcon", exe);
        key.SetValue("UninstallString", "\"" + update + "\" --uninstall");
        key.SetValue("QuietUninstallString", "\"" + update + "\" --uninstall --silent");
    }

    [SupportedOSPlatform("windows")]
    private static bool TryReadShortcut(string path, out string target, out string work)
    {
        target = "";
        work = "";
        try
        {
            var link = OpenLink(path);
            var type = link.GetType();
            target = type.InvokeMember("TargetPath", BindingFlags.GetProperty, null, link, null) as string ?? "";
            work = type.InvokeMember("WorkingDirectory", BindingFlags.GetProperty, null, link, null) as string ?? "";
            return target.Length > 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TargetInvocationException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    [SupportedOSPlatform("windows")]
    private static void SaveShortcut(string path, string target, string work)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var link = OpenLink(path);
        var type = link.GetType();
        type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, [target]);
        type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, [work]);
        type.InvokeMember("Description", BindingFlags.SetProperty, null, link, ["EliteLevel Discfolio"]);
        type.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
    }

    [SupportedOSPlatform("windows")]
    private static object OpenLink(string path)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("Shortcuts are unavailable.");
        var shell = Activator.CreateInstance(shellType)
            ?? throw new InvalidOperationException("Shortcuts are unavailable.");
        return shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, [path])
            ?? throw new InvalidOperationException("The shortcut could not be opened.");
    }

    private static void DeleteLegacy(string legacy)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            if (!Directory.Exists(legacy))
            {
                return;
            }

            try
            {
                Directory.Delete(legacy, recursive: true);
                return;
            }
            catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && attempt < 7)
            {
                Thread.Sleep(400);
            }
        }
    }

    private static void WaitForProcess(int? pid)
    {
        if (pid is not int id || id == Environment.ProcessId)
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

    private static int? ReadPid(string[] args)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals("--elitelevel-wait-pid", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(args[i + 1], out var pid))
            {
                return pid;
            }
        }

        return null;
    }

    private static bool Has(string[] args, string name)
        => args.Any(arg => arg.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static string ReadPhase(string logs)
    {
        try
        {
            var path = Path.Combine(logs, StateFileName);
            if (!File.Exists(path))
            {
                return "";
            }

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            return document.RootElement.TryGetProperty("phase", out var phase) ? phase.GetString() ?? "" : "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return "";
        }
    }

    private static void WritePhase(string logs, string phase, string legacy, string destination)
    {
        Directory.CreateDirectory(logs);
        var json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["phase"] = phase,
            ["legacy"] = legacy,
            ["destination"] = destination,
            ["utc"] = DateTime.UtcNow.ToString("O")
        });
        var path = Path.Combine(logs, StateFileName);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, path, overwrite: true);
    }

    private static void Log(string logs, string message)
    {
        try
        {
            Directory.CreateDirectory(logs);
            File.AppendAllText(Path.Combine(logs, LogFileName), DateTime.UtcNow.ToString("O") + " " + message + Environment.NewLine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
