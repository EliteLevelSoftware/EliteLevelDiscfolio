using Avalonia;
using Avalonia.Fonts.Inter;
using EliteLevel.Install;

namespace EliteLevel.Installer;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (Has(args, "--silent"))
        {
            var audience = Has(args, "--all-users") ? InstallAudience.AllUsers : InstallAudience.CurrentUser;
            var code = SetupRunner.Run(InstallerProfile.Load(), audience, ReadValue(args, "--install-dir"), Has(args, "--relaunch"), ReadPid(args), null);
            Environment.Exit(code);
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    private static bool Has(string[] args, string name)
        => args.Any(arg => arg.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static string? ReadValue(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static int? ReadPid(string[] args)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals("--wait-pid", StringComparison.OrdinalIgnoreCase) && int.TryParse(args[i + 1], out var pid))
            {
                return pid;
            }
        }

        return null;
    }
}
