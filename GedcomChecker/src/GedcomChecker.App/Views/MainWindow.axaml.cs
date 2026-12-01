using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CommunityToolkit.Mvvm.Input;
using GedcomChecker.App.ViewModels;

namespace GedcomChecker.App.Views;

public sealed partial class MainWindow : Window
{
    private readonly NativeMenuItem fileMenu = new() { Menu = new NativeMenu() };
    private readonly NativeMenuItem viewMenu = new() { Menu = new NativeMenu() };
    private readonly NativeMenuItem helpMenu = new() { Menu = new NativeMenu() };
    private readonly NativeMenuItem openItem = new();
    private readonly NativeMenuItem recheckItem = new();
    private readonly NativeMenuItem exportItem = new() { Menu = new NativeMenu() };
    private readonly NativeMenuItem markdownItem = new();
    private readonly NativeMenuItem jsonItem = new();
    private readonly NativeMenuItem introductionItem = new();
    private readonly NativeMenuItem[] tabItems = [new(), new(), new()];
    private WorkspaceViewModel? workspace;
    private IntroductionWindow? introduction;

    public MainWindow()
    {
        InitializeComponent();
        var mac = OperatingSystem.IsMacOS();
        WindowMenu.IsVisible = !mac;
        if (!mac)
            return;

        openItem.Gesture = new KeyGesture(Key.O, KeyModifiers.Meta);
        recheckItem.Gesture = new KeyGesture(Key.R, KeyModifiers.Meta);
        exportItem.Menu!.Items.Add(markdownItem);
        exportItem.Menu.Items.Add(jsonItem);
        fileMenu.Menu!.Items.Add(openItem);
        fileMenu.Menu.Items.Add(recheckItem);
        fileMenu.Menu.Items.Add(new NativeMenuItemSeparator());
        fileMenu.Menu.Items.Add(exportItem);
        for (var index = 0; index < tabItems.Length; index++)
        {
            var item = tabItems[index];
            item.Gesture = new KeyGesture(Key.D1 + index, KeyModifiers.Meta);
            item.ToggleType = MenuItemToggleType.Radio;
            viewMenu.Menu!.Items.Add(item);
        }

        introductionItem.Command = new RelayCommand(ShowIntroduction);
        helpMenu.Menu!.Items.Add(introductionItem);
        NativeMenu.SetMenu(this, new NativeMenu { Items = { fileMenu, viewMenu, helpMenu } });
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        if (workspace is not null)
            workspace.PropertyChanged -= OnWorkspacePropertyChanged;

        base.OnDataContextChanged(e);
        workspace = DataContext as WorkspaceViewModel;
        KeyBindings.Clear();
        if (workspace is null)
            return;

        if (OperatingSystem.IsMacOS())
        {
            openItem.Command = workspace.OpenCommand;
            recheckItem.Command = workspace.RecheckCommand;
            markdownItem.Command = workspace.ExportMarkdownCommand;
            jsonItem.Command = workspace.ExportJsonCommand;
            tabItems[0].Command = workspace.SelectValidationCommand;
            tabItems[1].Command = workspace.SelectAdviceCommand;
            tabItems[2].Command = workspace.SelectCompletenessCommand;
        }
        else
        {
            AddShortcut(Key.O, workspace.OpenCommand);
            AddShortcut(Key.R, workspace.RecheckCommand);
            AddShortcut(Key.D1, workspace.SelectValidationCommand);
            AddShortcut(Key.D2, workspace.SelectAdviceCommand);
            AddShortcut(Key.D3, workspace.SelectCompletenessCommand);
        }

        workspace.PropertyChanged += OnWorkspacePropertyChanged;
        RefreshMenu();
        RefreshMenuState();
    }

    private void AddShortcut(Key key, IRelayCommand command) =>
        KeyBindings.Add(new KeyBinding { Gesture = new KeyGesture(key, KeyModifiers.Control), Command = command });

    private void OnWorkspacePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkspaceViewModel.Texts))
            RefreshMenu();
        if (e.PropertyName is nameof(WorkspaceViewModel.ActiveTab) or nameof(WorkspaceViewModel.CanExportReport))
            RefreshMenuState();
    }

    private void RefreshMenu()
    {
        var texts = workspace!.Texts;
        fileMenu.Header = texts["FileMenu"];
        openItem.Header = texts["MenuOpenGedcom"];
        recheckItem.Header = texts["Recheck"];
        exportItem.Header = texts["ExportReport"];
        markdownItem.Header = texts["Markdown"];
        jsonItem.Header = texts["Json"];
        viewMenu.Header = texts["ViewMenu"];
        tabItems[0].Header = texts["Validation"];
        tabItems[1].Header = texts["Advisor"];
        tabItems[2].Header = texts["Completeness"];
        helpMenu.Header = texts["HelpMenu"];
        introductionItem.Header = texts["HelpIntro"];
        if (introduction is not null)
            introduction.DataContext = texts;
    }

    private void RefreshMenuState()
    {
        exportItem.IsEnabled = workspace!.CanExportReport;
        for (var index = 0; index < tabItems.Length; index++)
            tabItems[index].IsChecked = index == workspace.ActiveTab;
    }

    private void OpenIntroduction(object? sender, RoutedEventArgs e) => ShowIntroduction();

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
        if (OperatingSystem.IsMacOS())
            NativeMenu.SetMenu(introduction, NativeMenu.GetMenu(this));
        introduction.Closed += (_, _) => introduction = null;
        introduction.Show(this);
    }
}
