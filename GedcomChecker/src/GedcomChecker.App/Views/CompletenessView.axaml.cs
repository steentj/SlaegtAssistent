using Avalonia.Controls;
using Avalonia.Interactivity;
using GedcomChecker.App.ViewModels;

namespace GedcomChecker.App.Views;

public sealed partial class CompletenessView : UserControl
{
    public CompletenessView() => InitializeComponent();

    private void ClearPersonSearch(object? sender, RoutedEventArgs e)
    {
        if (DataContext is WorkspaceViewModel workspace)
            workspace.Search = "";
        PersonSearch.Focus();
    }
}
