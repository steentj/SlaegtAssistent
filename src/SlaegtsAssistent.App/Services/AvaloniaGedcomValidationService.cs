using Avalonia.Controls.ApplicationLifetimes;
using SlaegtsAssistent.App.Views;

namespace SlaegtsAssistent.App.Services;

public sealed class AvaloniaGedcomValidationService(IClassicDesktopStyleApplicationLifetime lifetime)
    : IGedcomValidationService
{
    private GedcomValidationWindow? _window;

    public void Show(string? activeFilePath)
    {
        if (lifetime.MainWindow is not { } owner)
            return;

        if (_window is { } existing)
        {
            existing.SetActiveFile(activeFilePath);
            existing.Activate();
            return;
        }

        var window = new GedcomValidationWindow();
        window.SetActiveFile(activeFilePath);
        _window = window;
        window.Closed += (_, _) => _window = null;
        window.Show(owner);
    }
}
