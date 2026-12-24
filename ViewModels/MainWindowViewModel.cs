using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services;
using GTAIVDowngradeUtilityWPF.Services.Radio;
using GTAIVDowngradeUtilityWPF.Views;
using MsBox.Avalonia.Enums;
using NLog;

namespace GTAIVDowngradeUtilityWPF.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private readonly SettingsService _settingsService;
    private readonly AppSettings _settings;
    private readonly MessageBoxDialogs _dialogs = new();

    private DowngradeOptions _options = new();
    private bool _syncing;
    private bool _tipOpen;

    private const string VersionTip =
        "1.0.8.0 is generally a better patch, as it fixes a few bugs, including VRAM detection and a few 60 FPS issues.\n\n" +
        "You may want to prefer 1.0.7.0 if your specific mods (LCPDFR, ScriptHookDotNet mods) don't support 1.0.8.0, " +
        "but generally it's recommended to keep it at 1.0.8.0.";

    private const string AdvancedTip =
        "Advanced Mode enables all toggles. They're hidden by default as the defaults for these options are fine for majority.\n\n" +
        "Don't touch these toggles if you have no idea what you're doing and read the tips.";

    private const string FullDowngradeTip =
        "This option will download and unpack extra files to match the old version files (almost) entirely.\n\n" +
        "The reason I don't do that from the start is to save space, and because it's really unnecessary to have the whole thing.";

    private const string OpenPreCeTip =
        "OpenPreCEPatch is the open-source successor to ZolikaPatch and is installed for singleplayer together with its XLivelessAddon companion.\n\n" +
        "Uncheck it if you want to install XLivelessAddon on its own. ZolikaPatch is still used for multiplayer configurations.";

    private const string RadioTip =
        "This option will prompt you to downgrade your radio later depending on your current options. It is not necessary to do, however.";

    private const string FusionFixTip =
        "This option installs FusionFix (and GFWL patch if downgrading for multiplayer) and/or Shader Fixes when downgrading for GTA Connected.\n\n" +
        "Generally not necessary, but it provides a lot of improvements&fixes to the shaders and visuals.";

    private const string FusionFixMinTip =
        "This option installs the FusionFix-GFWLMin patch, which overall increases the stability in Multiplayer by disabling anything that would only apply to Singleplayer but never Multiplayer.";

    private const string ZMenuTip =
        "This option installs ZMenu, a trainer commonly used in Multiplayer.";

    private const string GfwlSingleplayerTip =
        "This option will attempt to ensure GFWL compatibility by installing the GFWL redists and ensuring there is no xlive.dll in the folder.\n\n" +
        "This tool does not guarantee 100% compatibility, however. Also it's highly recommended to install ZolikaPatch if enabling this.";

    private const string GfwlMultiplayerTip =
        "This option will attempt to ensure GFWL compatibility by installing the GFWL redists and ensuring there is no xlive.dll in the folder.\n\n" +
        "This tool does not guarantee 100% compatibility, however.";

    private const string GtacTip =
        "This option will attempt to ensure GTAC compatibility, but not GFWL.";

    private const string BothTip =
        "This option will attempt to ensure simultaneous GFWL and GTAC compatibility.\n\n" +
        "Note that this will sacrifice stability in both GFWL and GTAC and slightly make graphics in GTAC worse. " +
        "Make two separate installs for maximized stability.";

    private const string SteamAchievementsTip =
        "This option installs Zolika's Steam Achievements mod to be able to get Steam achievements on downgraded copies.\n\n" +
        "Will not work with GFWL. Option is disabled if you don't have your game installed in `steamapps`.";

    private const string XlivelessTip =
        "This option installs XLivelessAddon, which adds extra fixes and launcher/DRM bypasses.\n\n" +
        "It is shipped as the companion to OpenPreCEPatch and can also be installed on its own in singleplayer without a full downgrade or OpenPreCEPatch. " +
        "Only available in singleplayer; it also works alongside GFWL compatibility.";

    public MainWindowViewModel()
        : this(new SettingsService(SettingsService.DefaultSettingsPath), new AppSettings())
    {
    }

    public MainWindowViewModel(SettingsService settingsService, AppSettings settings)
    {
        _settingsService = settingsService;
        _settings = settings;
        _options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer);
        PushOptionsToUi();
        UpdateUiFlags();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DirectoryLabelText))]
    public partial string GameDirectoryPath { get; set; } = string.Empty;

    public string DirectoryLabelText => string.IsNullOrWhiteSpace(GameDirectoryPath)
        ? "Set your game directory before using:"
        : "Game Directory:";

    [ObservableProperty]
    public partial FontWeight DirectoryLabelFontWeight { get; set; } = FontWeight.SemiBold;

    [ObservableProperty]
    public partial TextDecorationCollection? DirectoryLabelDecorations { get; set; } = TextDecorations.Underline;

    [ObservableProperty]
    public partial bool AdvancedMode { get; set; }

    [ObservableProperty]
    public partial bool TipsEnabled { get; set; } = true;

    [ObservableProperty]
    public partial bool IsOptionsEnabled { get; set; }

    [ObservableProperty]
    public partial bool IsDirectoryButtonEnabled { get; set; } = true;

    [ObservableProperty]
    public partial bool CanSwitchMode { get; set; } = true;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string DowngradeButtonText { get; set; } = "Downgrade";

    [ObservableProperty]
    public partial bool FullDowngrade { get; set; }

    [ObservableProperty]
    public partial bool DowngradeRadio { get; set; }

    [ObservableProperty]
    public partial bool MakeGfwlCompatible { get; set; }

    [ObservableProperty]
    public partial bool PatchSelected { get; set; } = true;

    [ObservableProperty]
    public partial bool FusionFixSelected { get; set; } = true;

    [ObservableProperty]
    public partial bool FusionFixMinSelected { get; set; }

    [ObservableProperty]
    public partial bool ZMenuSelected { get; set; }

    [ObservableProperty]
    public partial bool XLivelessSelected { get; set; }

    [ObservableProperty]
    public partial bool SteamAchievementsSelected { get; set; }

    [ObservableProperty]
    public partial bool IsVersion1070 { get; set; }

    [ObservableProperty]
    public partial bool IsVersion1080 { get; set; } = true;

    [ObservableProperty]
    public partial bool IsTargetGfwl { get; set; } = true;

    [ObservableProperty]
    public partial bool IsTargetGtac { get; set; }

    [ObservableProperty]
    public partial bool IsTargetBoth { get; set; }

    [ObservableProperty]
    public partial string AboutText { get; set; } = string.Empty;

    public bool IsSingleplayer => !_options.IsMultiplayer;

    public bool IsMultiplayer => _options.IsMultiplayer;

    public bool IsGtac => _options.IsGtac;

    public string ModeSwitchButtonText => _options.IsMultiplayer ? "Switch to singleplayer" : "Switch to multiplayer";

    public string FusionFixLabel => _options.FusionFixLabel;

    public string PatchLabel => _options.IsMultiplayer ? "ZolikaPatch" : "OpenPreCEPatch";

    public bool PatchEnabled => !_options.IsMultiplayer;

    public bool ShowXLivelessOption => AdvancedMode && !_options.IsMultiplayer;

    public bool FusionFixMinEnabled => _options.IsMultiplayer && _options.IsGfwl && _options.InstallFusionFix;

    public bool XlivelessEnabled => !_options.IsMultiplayer;

    public bool SteamAchievementsEnabled => _options.IsSteamInstall && !_options.IsGfwl;

    public async Task InitializeAsync(string? startupGameDirectory = null)
    {
        try
        {
            string? directory = startupGameDirectory;
            if (string.IsNullOrWhiteSpace(directory))
                directory = _settings.Directory;

            if (string.IsNullOrWhiteSpace(directory))
            {
                string localExe = Path.Combine(AppContext.BaseDirectory, "GTAIV.exe");
                if (File.Exists(localExe))
                {
                    Logger.Info($" GTAIV.exe found next to the utility - opening {AppContext.BaseDirectory}");
                    directory = AppContext.BaseDirectory;
                }
            }

            if (!string.IsNullOrWhiteSpace(directory))
                await TryOpenGameDirectoryAsync(directory).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, " Failed to initialize the main window.");
            await MessageBoxService.ShowErrorAsync(
                "Startup error",
                $"Could not initialize the utility:\n\n{ex.Message}").ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private async Task SelectDirectoryAsync()
    {
        Logger.Info(" User is selecting the game folder...");

        try
        {
            while (!IsBusy)
            {
                IStorageFolder? folder = await ShowFolderPickerAsync();
                if (folder is null)
                    break;

                if (await TryOpenGameDirectoryAsync(folder.Path.LocalPath).ConfigureAwait(true))
                    break;
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, " Folder selection failed.");
            await MessageBoxService.ShowErrorAsync(
                "Folder selection failed",
                $"Could not open the selected game folder:\n\n{ex.Message}").ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void SwitchMode()
    {
        if (IsBusy)
            return;

        DowngradeMode newMode = _options.IsMultiplayer ? DowngradeMode.Singleplayer : DowngradeMode.Multiplayer;
        Logger.Debug($" User switched to {newMode}.");
        _options = DowngradeOptionRules.SwitchMode(_options, newMode);
        PushOptionsToUi();
    }

    [RelayCommand]
    private async Task DowngradeAsync()
    {
        if (IsBusy)
            return;

        if (string.IsNullOrWhiteSpace(GameDirectoryPath) || !Directory.Exists(GameDirectoryPath))
        {
            await MessageBoxService.ShowErrorAsync(
                "No game directory", "Select your GTA IV game directory before downgrading.").ConfigureAwait(true);
            return;
        }

        DowngradeOptions runOptions = _options;
        IsBusy = true;
        DowngradeButtonText = "Downgrading...";

        try
        {
            var progress = new Progress<DowngradeProgress>(update => DowngradeButtonText = update.Message);
            string filesRoot = Path.Combine(AppContext.BaseDirectory, "Files");
            var packages = new PackageService(
                filesRoot,
                new GitHubReleaseService(),
                _settingsService,
                _settings,
                progress);
            var service = new DowngradeService(
                _dialogs,
                packages,
                new RedistributableService(),
                new NativeRadioInstaller(new ProcessRunner()),
                progress);

            DowngradeOutcome outcome = await service.RunAsync(runOptions, GameDirectoryPath).ConfigureAwait(true);

            if (outcome == DowngradeOutcome.Completed)
            {
                await _dialogs.ShowInfoAsync(
                    "Downgrade complete",
                    "Your game has been downgraded in accordance with selected options!\n\n" +
                    "Consider using my Setup Utility aswell for installing DXVK.").ConfigureAwait(true);
            }
        }
        catch (OperationCanceledException)
        {
            Logger.Info(" Downgrade cancelled.");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, " Downgrade failed.");
            await MessageBoxService.ShowErrorAsync(
                "Downgrade failed",
                ex.Message + "\n\nCheck GTAIVDowngradeUtilityLog.txt for more details.").ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
            DowngradeButtonText = "Downgrade";
            UpdateUiFlags();
        }
    }

    [RelayCommand]
    private static async Task OpenHyperlinkAsync(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return;

        Logger.Debug($" Opening hyperlink: {url}");
        try
        {
            ShellService.OpenUrl(url);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, " Could not open hyperlink.");
            await MessageBoxService.ShowErrorAsync(
                "Could not open link",
                $"Could not open the link:\n\n{url}\n\n{ex.Message}").ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private async Task AboutAsync()
    {
        try
        {
            Logger.Debug(" User opened the About window.");
            AboutText = BuildAboutText();

            var window = new AboutWindow { DataContext = this };
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime
                {
                    MainWindow: { } owner
                })
            {
                await window.ShowDialog(owner).ConfigureAwait(true);
            }
            else
            {
                window.Show();
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, " Could not open the About window.");
            await MessageBoxService.ShowErrorAsync(
                "About window failed",
                $"Could not open the About window:\n\n{ex.Message}").ConfigureAwait(true);
        }
    }

    partial void OnGameDirectoryPathChanged(string value)
    {
        UpdateUiFlags();
    }

    partial void OnIsBusyChanged(bool value)
    {
        UpdateUiFlags();
    }

    partial void OnAdvancedModeChanged(bool value)
    {
        if (_syncing)
            return;

        if (value)
        {
            NotifyDerivedUiState();
            ShowTip(AdvancedTip);
            return;
        }

        _options = DowngradeOptionRules.LeaveAdvanced(_options);
        PushOptionsToUi();
    }

    partial void OnFullDowngradeChanged(bool value)
    {
        if (_syncing)
            return;

        _options = DowngradeOptionRules.WithFullDowngrade(_options, value);
        PushOptionsToUi();
        ShowTip(FullDowngradeTip);
    }

    partial void OnDowngradeRadioChanged(bool value)
    {
        if (_syncing)
            return;

        _options = DowngradeOptionRules.WithDowngradeRadio(_options, value);
        PushOptionsToUi();
        ShowTip(RadioTip);
    }

    partial void OnMakeGfwlCompatibleChanged(bool value)
    {
        if (_syncing)
            return;

        _options = DowngradeOptionRules.WithGfwlCompatibility(_options, value);
        PushOptionsToUi();
        ShowTip(GfwlSingleplayerTip);
    }

    partial void OnPatchSelectedChanged(bool value)
    {
        if (_syncing)
            return;

        if (_options.IsMultiplayer)
            return;

        _options = DowngradeOptionRules.WithOpenPreCe(_options, value);
        PushOptionsToUi();
        ShowTip(OpenPreCeTip);
    }

    partial void OnFusionFixSelectedChanged(bool value)
    {
        if (_syncing)
            return;

        _options = DowngradeOptionRules.WithFusionFix(_options, value);
        PushOptionsToUi();
        ShowTip(FusionFixTip);
    }

    partial void OnFusionFixMinSelectedChanged(bool value)
    {
        if (_syncing)
            return;

        _options = DowngradeOptionRules.WithFusionFixMin(_options, value);
        PushOptionsToUi();
        ShowTip(FusionFixMinTip);
    }

    partial void OnZMenuSelectedChanged(bool value)
    {
        if (_syncing)
            return;

        _options = DowngradeOptionRules.WithZMenu(_options, value);
        PushOptionsToUi();
        ShowTip(ZMenuTip);
    }

    partial void OnXLivelessSelectedChanged(bool value)
    {
        if (_syncing)
            return;

        _options = DowngradeOptionRules.WithXLiveless(_options, value);
        PushOptionsToUi();
        ShowTip(XlivelessTip);
    }

    partial void OnSteamAchievementsSelectedChanged(bool value)
    {
        if (_syncing)
            return;

        _options = DowngradeOptionRules.WithSteamAchievements(_options, value);
        PushOptionsToUi();
        ShowTip(SteamAchievementsTip);
    }

    partial void OnIsVersion1070Changed(bool value)
    {
        if (_syncing || !value)
            return;

        _options = DowngradeOptionRules.WithVersion(_options, GameVersion.Patch1070);
        PushOptionsToUi();
        ShowTip(VersionTip);
    }

    partial void OnIsVersion1080Changed(bool value)
    {
        if (_syncing || !value)
            return;

        _options = DowngradeOptionRules.WithVersion(_options, GameVersion.Patch1080);
        PushOptionsToUi();
        ShowTip(VersionTip);
    }

    partial void OnIsTargetGfwlChanged(bool value)
    {
        if (_syncing || !value)
            return;

        _options = DowngradeOptionRules.WithMultiplayerTarget(_options, MultiplayerTarget.Gfwl);
        PushOptionsToUi();
        ShowTip(GfwlMultiplayerTip);
    }

    partial void OnIsTargetGtacChanged(bool value)
    {
        if (_syncing || !value)
            return;

        _options = DowngradeOptionRules.WithMultiplayerTarget(_options, MultiplayerTarget.Gtac);
        PushOptionsToUi();
        ShowTip(GtacTip);
    }

    partial void OnIsTargetBothChanged(bool value)
    {
        if (_syncing || !value)
            return;

        _options = DowngradeOptionRules.WithMultiplayerTarget(_options, MultiplayerTarget.Both);
        PushOptionsToUi();
        ShowTip(BothTip);
    }

    private void PushOptionsToUi()
    {
        _syncing = true;
        try
        {
            FullDowngrade = _options.FullDowngrade;
            DowngradeRadio = _options.DowngradeRadio;
            MakeGfwlCompatible = _options.MakeGfwlCompatible;
            PatchSelected = _options.IsMultiplayer
                ? _options.InstallZolikaPatch
                : _options.InstallOpenPreCe;
            FusionFixSelected = _options.InstallFusionFix;
            FusionFixMinSelected = _options.InstallFusionFixMin;
            ZMenuSelected = _options.InstallZMenu;
            XLivelessSelected = _options.InstallXLiveless;
            SteamAchievementsSelected = _options.InstallSteamAchievements;
            IsVersion1070 = _options.Version == GameVersion.Patch1070;
            IsVersion1080 = _options.Version == GameVersion.Patch1080;
            IsTargetGfwl = _options.IsMultiplayer && _options.MultiplayerTarget == MultiplayerTarget.Gfwl;
            IsTargetGtac = _options.IsMultiplayer && _options.MultiplayerTarget == MultiplayerTarget.Gtac;
            IsTargetBoth = _options.IsMultiplayer && _options.MultiplayerTarget == MultiplayerTarget.Both;
        }
        finally
        {
            _syncing = false;
        }

        NotifyDerivedUiState();
    }

    private void NotifyDerivedUiState()
    {
        OnPropertyChanged(nameof(IsSingleplayer));
        OnPropertyChanged(nameof(IsMultiplayer));
        OnPropertyChanged(nameof(IsGtac));
        OnPropertyChanged(nameof(ModeSwitchButtonText));
        OnPropertyChanged(nameof(FusionFixLabel));
        OnPropertyChanged(nameof(PatchLabel));
        OnPropertyChanged(nameof(PatchEnabled));
        OnPropertyChanged(nameof(ShowXLivelessOption));
        OnPropertyChanged(nameof(FusionFixMinEnabled));
        OnPropertyChanged(nameof(XlivelessEnabled));
        OnPropertyChanged(nameof(SteamAchievementsEnabled));
    }

    private void UpdateUiFlags()
    {
        bool hasDirectory = !string.IsNullOrWhiteSpace(GameDirectoryPath);
        IsOptionsEnabled = hasDirectory && !IsBusy;
        IsDirectoryButtonEnabled = !IsBusy;
        CanSwitchMode = !IsBusy;
    }

    private async Task<bool> TryOpenGameDirectoryAsync(string folderPath)
    {
        Logger.Info(" Checking the selected game folder...");

        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath) ||
            !File.Exists(Path.Combine(folderPath, "GTAIV.exe")))
        {
            await MessageBoxService.ShowAsync(
                "Invalid game folder",
                "The selected folder does not contain GTAIV.exe. Try again.",
                Icon.Error).ConfigureAwait(true);
            return false;
        }

        GameInstallationInfo info = GameVersionService.GetInstallationInfo(folderPath);
        if (!info.IsSupported)
        {
            await MessageBoxService.ShowAsync(
                "Invalid game folder",
                "The selected folder does not contain a supported GTA IV installation. " +
                "GTAIV.exe must be version 1.0.x (retail) or 1.2.x (Steam/Rockstar).",
                Icon.Error).ConfigureAwait(true);
            return false;
        }

        if (GameInstallationService.PathRequiresElevation(info.Directory) &&
            !GameInstallationService.IsRunningAsAdministrator())
        {
            await SaveDirectorySettingAsync(info.Directory).ConfigureAwait(true);
            await MessageBoxService.ShowAsync(
                "Elevation required",
                "Your game is located in Program Files, which requires elevated permissions to be modified.\n\n" +
                "Pressing 'Ok' will restart the app with elevated permissions.",
                Icon.Info).ConfigureAwait(true);

            try
            {
                if (ShellService.RestartElevated())
                {
                    if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                        desktop.Shutdown();
                    else
                        Environment.Exit(0);
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, " Failed to elevate.");
                await MessageBoxService.ShowErrorAsync(
                    "Elevation failed",
                    "Could not restart with administrator permissions. Run the utility as administrator manually.").ConfigureAwait(true);
            }

            return false;
        }

        if (info.IsRetail)
        {
            Logger.Debug(" Folder contains a retail exe already.");
            await MessageBoxService.ShowAsync(
                "Already downgraded?",
                "Your game exe is already downgraded, proceeding to use the tool may produce unexpected results and corrupt the game.",
                Icon.Warning).ConfigureAwait(true);
        }
        else
        {
            Logger.Debug(" Folder contains an exe of Steam/Rockstar version.");
        }

        bool isSteamDirectory = info.IsSteamDirectory;
        _options = DowngradeOptionRules.DefaultsFor(_options.Mode) with { IsSteamInstall = isSteamDirectory };
        await SaveDirectorySettingAsync(info.Directory).ConfigureAwait(true);

        GameDirectoryPath = info.Directory;
        DirectoryLabelFontWeight = FontWeight.Normal;
        DirectoryLabelDecorations = null;
        PushOptionsToUi();
        UpdateUiFlags();
        Logger.Info($" Selected game folder: {info.Directory} (version {info.VersionString}).");
        return true;
    }

    private async Task SaveDirectorySettingAsync(string directory)
    {
        _settings.Directory = directory;
        try
        {
            _settingsService.Save(_settings);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, " Could not save the selected game directory to settings.");
            await MessageBoxService.ShowErrorAsync(
                "Settings error",
                $"Could not save your settings:\n\n{ex.Message}").ConfigureAwait(true);
        }
    }

    private static async Task<IStorageFolder?> ShowFolderPickerAsync()
    {
        var topLevel = TopLevel.GetTopLevel(
            Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime
                ? (Application.Current.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow
                : null);

        if (topLevel is null)
            return null;

        IStorageFolder? suggestedStart = null;
        try
        {
            suggestedStart = await topLevel.StorageProvider.TryGetFolderFromPathAsync(
                @"C:\Program Files (x86)\Steam\steamapps\common\Grand Theft Auto IV\GTAIV");
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or ArgumentException)
        {
            Logger.Debug(ex, " Could not suggest the default Steam folder.");
        }

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select your GTA IV folder",
            AllowMultiple = false,
            SuggestedStartLocation = suggestedStart
        });

        return folders.Count > 0 ? folders[0] : null;
    }

    private void ShowTip(string message)
    {
        if (!TipsEnabled || _tipOpen || IsBusy)
            return;

        Logger.Debug(" Displaying a tip...");
        _ = ShowTipAsync(message);
    }

    private async Task ShowTipAsync(string message)
    {
        if (_tipOpen)
            return;

        _tipOpen = true;
        try
        {
            await MessageBoxService.ShowAsync("Tip", message, Icon.Info).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, " Could not display tip dialog.");
        }
        finally
        {
            _tipOpen = false;
        }
    }

    private string BuildAboutText()
    {
        string ual = string.IsNullOrWhiteSpace(_settings.UltimateAsiLoaderVersion)
            ? "Not downloaded"
            : _settings.UltimateAsiLoaderVersion;
        string openPreCe = string.IsNullOrWhiteSpace(_settings.OpenPreCeVersion)
            ? "Not downloaded"
            : _settings.OpenPreCeVersion;
        string xliveless = string.IsNullOrWhiteSpace(_settings.XlivelessAddonVersion)
            ? "Not downloaded"
            : _settings.XlivelessAddonVersion;
        string fusionFix = string.IsNullOrWhiteSpace(_settings.FusionFixVersion)
            ? "Not downloaded"
            : string.IsNullOrWhiteSpace(_settings.FusionFixVariant)
                ? _settings.FusionFixVersion
                : $"{_settings.FusionFixVersion} ({_settings.FusionFixVariant})";

        string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? string.Empty;
        return "This software is made by Gillian for the RevIVal Community and the Modding Guide.\n\n" +
               $"Downloaded Ultimate ASI Loader: {ual}\n" +
               $"Downloaded OpenPreCEPatch: {openPreCe}\n" +
               $"Downloaded XLivelessAddon: {xliveless}\n" +
               $"Downloaded FusionFix: {fusionFix}\n" +
               $"Version: {version}";
    }
}
