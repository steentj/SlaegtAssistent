using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input.Platform;
using GedcomChecker.App.ViewModels;

namespace GedcomChecker.App.Views;

public sealed partial class SourceWindow : Window
{
    public SourceWindow() => InitializeComponent();

    private void CloseClicked(object? sender, RoutedEventArgs args) => Close();

    private async void CopyPageClicked(object? sender, RoutedEventArgs args)
    {
        if (DataContext is SourceViewModel model && Clipboard is { } clipboard)
            await clipboard.SetTextAsync(string.Join(Environment.NewLine, model.Lines.Select(line => line.Text)));
    }
}
