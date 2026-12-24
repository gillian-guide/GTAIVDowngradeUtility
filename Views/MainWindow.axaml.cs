using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using GTAIVDowngradeUtilityWPF.ViewModels;

namespace GTAIVDowngradeUtilityWPF.Views;

public partial class MainWindow : Window
{
    private MainWindowViewModel? _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _viewModel = DataContext as MainWindowViewModel;

        if (_viewModel is not null)
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(MainWindowViewModel.AdvancedMode)
            or nameof(MainWindowViewModel.IsMultiplayer)
            or nameof(MainWindowViewModel.IsGtac)
            or nameof(MainWindowViewModel.IsOptionsEnabled)
            or nameof(MainWindowViewModel.FusionFixLabel)
            or nameof(MainWindowViewModel.PatchLabel)
            or nameof(MainWindowViewModel.ShowXLivelessOption)
            or nameof(MainWindowViewModel.ModeSwitchButtonText)
            or nameof(MainWindowViewModel.DowngradeButtonText)))
        {
            return;
        }

        // SizeToContent is measured before option panels are toggled or their text changes.
        // Re-measure once the layout-affecting property has been applied.
        Dispatcher.UIThread.Post(() =>
        {
            InvalidateMeasure();
            InvalidateArrange();
        }, DispatcherPriority.Loaded);
    }
}
