using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using MsBox.Avalonia;
using MsBox.Avalonia.Base;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Enums;
using WindowStartupLocation = Avalonia.Controls.WindowStartupLocation;

namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// Single entry point for modal dialogs. Every message box gets the same owner, sizing and
/// newline handling instead of each caller repeating the parameter object.
/// </summary>
public static class MessageBoxService
{
    public static async Task<ButtonResult> ShowAsync(
        string title,
        string message,
        Icon icon = Icon.Info,
        ButtonEnum buttons = ButtonEnum.Ok)
    {
        var box = MessageBoxManager.GetMessageBoxStandard(new MessageBoxStandardParams
        {
            ContentTitle = title,
            ContentMessage = message,
            ButtonDefinitions = buttons,
            Icon = icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            MaxWidth = 600,
            ShowInCenter = true
        });

        return await ShowAsync(box);
    }

    public static async Task<bool> ConfirmAsync(string title, string message) =>
        await ShowAsync(title, message, Icon.Question, ButtonEnum.YesNo) == ButtonResult.Yes;

    public static Task ShowInfoAsync(string title, string message) =>
        ShowAsync(title, message, Icon.Info);

    public static Task ShowWarningAsync(string title, string message) =>
        ShowAsync(title, message, Icon.Warning);

    public static async Task ShowErrorAsync(string title, string message)
    {
        await ShowAsync(title, message, Icon.Error);
    }

    private static async Task<ButtonResult> ShowAsync(IMsBox<ButtonResult> box)
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime
            {
                MainWindow: { } owner
            })
        {
            return await box.ShowWindowDialogAsync(owner);
        }

        return await box.ShowAsync();
    }
}
