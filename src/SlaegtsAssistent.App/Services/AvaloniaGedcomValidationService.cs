using System;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using SlaegtsAssistent.App.Views;

namespace SlaegtsAssistent.App.Services;

public sealed class AvaloniaGedcomValidationService(IClassicDesktopStyleApplicationLifetime lifetime)
    : IGedcomValidationService
{
    internal GedcomValidationWindow? CurrentWindow { get; private set; }

    public void Show(string? activeFilePath, Func<string, string, string?> openPersonInEditor)
    {
        if (lifetime.MainWindow is not { } owner)
            return;

        if (CurrentWindow is { } existing)
        {
            existing.SetActiveFile(activeFilePath);
            if (existing.WindowState == WindowState.Minimized)
                existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }

        var window = new GedcomValidationWindow((path, xref) =>
        {
            var message = openPersonInEditor(path, xref);
            if (message is null)
                owner.Activate();
            return message;
        });
        window.SetActiveFile(activeFilePath);
        CurrentWindow = window;
        void CloseWithMainWindow(object? sender, EventArgs args) => window.Close();

        owner.Closed += CloseWithMainWindow;
        window.Closed += (_, _) =>
        {
            owner.Closed -= CloseWithMainWindow;
            CurrentWindow = null;
        };
        window.Show();
    }
}
