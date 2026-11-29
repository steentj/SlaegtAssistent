using Avalonia.Controls;
using Avalonia.Interactivity;

namespace GedcomChecker.App.Views;

public sealed partial class SourceWindow : Window
{
    public SourceWindow() => InitializeComponent();

    private void CloseClicked(object? sender, RoutedEventArgs args) => Close();
}
