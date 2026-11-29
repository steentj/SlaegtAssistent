using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using GedcomChecker.App.ViewModels;
using GedcomChecker.App.Views;
using GedcomChecker.Core;

namespace GedcomChecker.App;

public sealed class App : Application
{
    public override void Initialize()
    {
        Name = new Texts()["Title"];
        AvaloniaXamlLoader.Load(this);

        if (OperatingSystem.IsMacOS())
            NativeMenu.SetMenu(this, new NativeMenu());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            var workspace = new WorkspaceViewModel(new DesktopFiles(window));
            window.DataContext = workspace;
            desktop.MainWindow = window;
            if (desktop.Args is [var file])
                window.Opened += async (_, _) => await workspace.LoadAsync(file);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
