using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace GedcomChecker.App.Views;

public sealed partial class ValidationView : UserControl
{
    public static readonly DirectProperty<ValidationView, bool> CompactResultsProperty =
        AvaloniaProperty.RegisterDirect<ValidationView, bool>(nameof(CompactResults), view => view.CompactResults);

    public static readonly DirectProperty<ValidationView, GridLength> RecordColumnWidthProperty =
        AvaloniaProperty.RegisterDirect<ValidationView, GridLength>(nameof(RecordColumnWidth), view => view.RecordColumnWidth);

    private bool compactResults;
    private GridLength recordColumnWidth = new(78);
    private GridLength inspectorWidth = new(300);

    public ValidationView() => InitializeComponent();

    public bool CompactResults => compactResults;
    public GridLength RecordColumnWidth => recordColumnWidth;

    private void UpdateResultWidth(object? sender, SizeChangedEventArgs e)
    {
        var compact = e.NewSize.Width < 680;
        SetAndRaise(CompactResultsProperty, ref compactResults, compact);
        SetAndRaise(RecordColumnWidthProperty, ref recordColumnWidth, new GridLength(compact ? 0 : 78));
    }

    private void ToggleDetails(object? sender, RoutedEventArgs e)
    {
        var inspectorColumn = ValidationLayout.ColumnDefinitions[3];
        if (DetailsToggle.IsChecked == true)
        {
            inspectorColumn.MinWidth = 240;
            inspectorColumn.Width = inspectorWidth;
        }
        else
        {
            inspectorWidth = inspectorColumn.Width;
            inspectorColumn.MinWidth = 0;
            inspectorColumn.Width = new GridLength(0);
        }
    }
}
