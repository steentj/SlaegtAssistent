using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using GedcomChecker.Presentation.ViewModels;
using GedcomChecker.Presentation.Views;

namespace SlaegtsAssistent.App.Views;

public sealed partial class GedcomValidationWindow : Window
{
    private readonly WorkspaceViewModel _workspace;
    private string? _activeFilePath;

    public GedcomValidationWindow() : this(null)
    {
    }

    internal GedcomValidationWindow(Func<string, string, string?>? openPersonInEditor)
    {
        InitializeComponent();
        _workspace = new WorkspaceViewModel(new DesktopFiles(this), allowLanguageSelection: false, openPersonInEditor);
        DataContext = _workspace;
        Closed += (_, _) => _workspace.CancelAnalysis();
    }

    public void SetActiveFile(string? path)
    {
        _activeFilePath = string.IsNullOrWhiteSpace(path) ? null : path;
        ActiveFilePanel.IsVisible = _activeFilePath is not null;
        ActiveFileName.Text = $"Aktiv fil · {Path.GetFileName(_activeFilePath)}";
        ToolTip.SetTip(ActiveFileName, _activeFilePath);
    }

    private async void CheckActiveFile(object? sender, RoutedEventArgs e)
    {
        if (_activeFilePath is { } path && _workspace.CanWork)
            await _workspace.LoadAsync(path);
    }
}
