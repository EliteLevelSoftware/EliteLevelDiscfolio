using Avalonia;
using Velopack;

namespace EliteLevel.Disc.App;

internal static class Program
{
    public static string[] StartupArgs { get; private set; } = [];

    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        if (IsVelopackHook(args))
        {
            return;
        }

        try
        {
            Services.DiscfolioData.MigrateLegacy();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        if (Services.InstallRelocation.TryHandle(args, out var exitCode))
        {
            Environment.Exit(exitCode);
        }

        try
        {
            Services.LegacyDataLaunch.Note();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        StartupArgs = args;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    private static bool IsVelopackHook(string[] args)
        => args.Length > 0 && (args[0].StartsWith("--veloapp-", StringComparison.OrdinalIgnoreCase)
            || args[0].StartsWith("--squirrel-", StringComparison.OrdinalIgnoreCase));
}
