using System.Diagnostics;
using EliteLevel.Install;

namespace EliteLevel.Updates;

public static class UpdateApply
{
    public static void Start(string installerPath, int waitForProcessId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installerPath);
        if (OperatingSystem.IsWindows())
        {
            var audience = InstallAudienceChoice.FromWindowsInstall(
                AppContext.BaseDirectory,
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            var arguments = "--silent --relaunch --wait-pid " + waitForProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (audience == InstallAudience.AllUsers)
            {
                arguments += " --all-users";
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = installerPath,
                Arguments = arguments,
                UseShellExecute = true
            });
            return;
        }

        if (OperatingSystem.IsMacOS())
        {
            var audience = InstallAudienceChoice.FromMacInstall(
                AppContext.BaseDirectory,
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            Process.Start(new ProcessStartInfo
            {
                FileName = "installer",
                Arguments = InstallAudienceChoice.MacArguments(installerPath, audience),
                UseShellExecute = false
            });
            return;
        }

        var appImage = Environment.GetEnvironmentVariable("APPIMAGE");
        if (string.IsNullOrWhiteSpace(appImage))
        {
            throw new InvalidOperationException("Updates apply to the installed app.");
        }

        ReplaceAppImage(installerPath, appImage);
        Process.Start(new ProcessStartInfo
        {
            FileName = appImage,
            UseShellExecute = false
        });
    }

    public static void ReplaceAppImage(string downloaded, string appImagePath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(appImagePath))
            ?? throw new InvalidOperationException("The AppImage path has no directory.");
        var temporary = Path.Combine(directory, Path.GetFileName(appImagePath) + ".new");
        File.Copy(downloaded, temporary, overwrite: true);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }

        File.Move(temporary, appImagePath, overwrite: true);
    }
}
