using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using CommunityToolkit.Mvvm.Input;
using GedcomChecker.App.ViewModels;

namespace GedcomChecker.App.Views;

public sealed partial class MainWindow : Window
{
    private readonly NativeMenuItem fileMenu = new() { Menu = new NativeMenu() };
    private readonly NativeMenuItem helpMenu = new() { Menu = new NativeMenu() };
    private readonly NativeMenuItem openGedcomItem = new();
    private readonly NativeMenuItem introductionItem = new();
    private WorkspaceViewModel? workspace;
    private IntroductionWindow? introduction;

    public MainWindow()
    {
        InitializeComponent();
        var mac = OperatingSystem.IsMacOS();
        var modifier = mac ? KeyModifiers.Meta : KeyModifiers.Control;
        var openGesture = new KeyGesture(Key.O, modifier);
        RecheckButton.HotKey = new KeyGesture(Key.R, modifier);

        if (!mac)
            OpenButton.HotKey = openGesture;

        openGedcomItem.Gesture = openGesture;
        introductionItem.Command = new RelayCommand(ShowIntroduction);
        fileMenu.Menu!.Items.Add(openGedcomItem);
        helpMenu.Menu!.Items.Add(introductionItem);
        NativeMenu.SetMenu(this, new NativeMenu { Items = { fileMenu, helpMenu } });
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        if (workspace is not null)
            workspace.PropertyChanged -= OnWorkspacePropertyChanged;

        base.OnDataContextChanged(e);
        workspace = DataContext as WorkspaceViewModel;
        openGedcomItem.Command = workspace?.OpenCommand;
        if (workspace is not null)
        {
            workspace.PropertyChanged += OnWorkspacePropertyChanged;
            RefreshMenu();
        }
    }

    private void OnWorkspacePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkspaceViewModel.Texts))
            RefreshMenu();
    }

    private void RefreshMenu()
    {
        var texts = workspace!.Texts;
        fileMenu.Header = texts["FileMenu"];
        openGedcomItem.Header = texts["MenuOpenGedcom"];
        helpMenu.Header = texts["HelpMenu"];
        introductionItem.Header = texts["HelpIntro"];
        if (introduction is not null)
            introduction.DataContext = texts;
    }

    private void ShowIntroduction()
    {
        if (introduction is not null)
        {
            introduction.Activate();
            return;
        }

        if (workspace is null)
            return;

        introduction = new IntroductionWindow { DataContext = workspace.Texts };
        NativeMenu.SetMenu(introduction, NativeMenu.GetMenu(this));
        introduction.Closed += (_, _) => introduction = null;
        introduction.Show(this);
    }
}
