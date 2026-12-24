using Avalonia;

namespace GTAIVDowngradeUtilityWPF;

internal sealed class Program
{
    /// <summary>
    /// Optional startup override (<c>--game-dir &lt;folder&gt;</c>) used for automation and quick checks.
    /// </summary>
    public static string? StartupGameDirectory { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Length >= 2 && args[0].Equals("--game-dir", StringComparison.OrdinalIgnoreCase))
            StartupGameDirectory = args[1];

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
