namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// Prompt boundary used by the downgrade orchestration. Implemented by <see cref="MessageBoxDialogs"/>
/// in the app and replaced with a fake in tests.
/// </summary>
public interface IDowngradeDialogs
{
    Task<bool> ConfirmAsync(string title, string message);

    Task ShowInfoAsync(string title, string message);
}

public sealed class MessageBoxDialogs : IDowngradeDialogs
{
    public Task<bool> ConfirmAsync(string title, string message) =>
        MessageBoxService.ConfirmAsync(title, message);

    public Task ShowInfoAsync(string title, string message) =>
        MessageBoxService.ShowInfoAsync(title, message);
}
