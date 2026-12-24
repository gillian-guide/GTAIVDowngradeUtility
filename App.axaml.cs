using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services;
using GTAIVDowngradeUtilityWPF.ViewModels;
using GTAIVDowngradeUtilityWPF.Views;
using NLog;

namespace GTAIVDowngradeUtilityWPF;

public partial class App : Application
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override async void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settingsService = new SettingsService(
                SettingsService.DefaultSettingsPath,
                SettingsService.DefaultLegacyConfigPath);
            AppSettings settings = settingsService.Load();

            bool debug = settings.DebugLogs ||
                         File.Exists(Path.Combine(AppContext.BaseDirectory, "DEBUG"));
            string logPath = Path.Combine(AppContext.BaseDirectory, "GTAIVDowngradeUtilityLog.txt");
            try
            {
                if (File.Exists(logPath))
                    File.Delete(logPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Keep the previous log when another process has it open.
            }

            LogLevel minimumFileLevel = debug ? LogLevel.Debug : LogLevel.Info;
            LogManager.Setup().LoadConfiguration(builder =>
            {
                builder.ForLogger().FilterMinLevel(LogLevel.Debug).WriteToConsole();
                builder.ForLogger().FilterMinLevel(minimumFileLevel).WriteToFile(fileName: logPath);
            });

            AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
                Logger.Error($" Unhandled exception: {eventArgs.ExceptionObject}");

            Dispatcher.UIThread.UnhandledException += (_, eventArgs) =>
            {
                Logger.Error(eventArgs.Exception, " Unhandled UI exception.");
                eventArgs.Handled = true;
                _ = ShowUnexpectedErrorAsync(eventArgs.Exception);
            };

            Logger.Info(" Initializing the application...");

            var viewModel = new MainWindowViewModel(settingsService, settings);
            var mainWindow = new MainWindow
            {
                DataContext = viewModel
            };

            desktop.MainWindow = mainWindow;
            mainWindow.Show();

            try
            {
                await viewModel.InitializeAsync(Program.StartupGameDirectory);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, " Failed to initialize the main window.");
                await MessageBoxService.ShowErrorAsync(
                    "Startup error",
                    $"The utility could not finish starting:\n\n{ex.Message}\n\nCheck GTAIVDowngradeUtilityLog.txt for more details.")
                    .ConfigureAwait(true);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static async Task ShowUnexpectedErrorAsync(Exception exception)
    {
        try
        {
            await MessageBoxService.ShowErrorAsync(
                "Unexpected error",
                $"An unexpected error occurred:\n\n{exception.Message}\n\nCheck GTAIVDowngradeUtilityLog.txt for more details.")
                .ConfigureAwait(false);
        }
        catch (Exception dialogException)
        {
            Logger.Error(dialogException, " Could not display the unexpected-error dialog.");
        }
    }
}
