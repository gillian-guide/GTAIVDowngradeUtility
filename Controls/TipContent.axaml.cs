using Avalonia;
using Avalonia.Controls;

namespace GTAIVDowngradeUtilityWPF.Controls;

public partial class TipContent : UserControl
{
    public static readonly StyledProperty<string?> DescriptionProperty =
        AvaloniaProperty.Register<TipContent, string?>(nameof(Description));

    static TipContent()
    {
        DescriptionProperty.Changed.AddClassHandler<TipContent>((control, args) =>
            control.DescriptionText.Text = args.NewValue as string);
    }

    public TipContent()
    {
        InitializeComponent();
    }

    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }
}
