using System;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using System.Linq;
using Avalonia.Input;
using Avalonia.Interactivity;
using CommunityToolkit.Mvvm.Input;
using SlaegtsAssistent.App.ViewModels;
using SlaegtsAssistent.App.Views.Markdown;

namespace SlaegtsAssistent.App.Views;

public partial class MainWindow
{
    private Control? _lastTextEditor;
    private OllamaDebugLogWindow? _ollamaLogWindow;

    private void InitializeMenus(MainWindowViewModel model)
    {
        var mac = OperatingSystem.IsMacOS();
        var modifier = mac ? KeyModifiers.Meta : KeyModifiers.Control;
        var export = new RelayCommand(() => ShowBiographyExport(null, new RoutedEventArgs()));
        var close = new RelayCommand(Close);
        var undo = new RelayCommand(() => EditFocused(text => text.Undo(), biography => biography.Undo()));
        var redo = new RelayCommand(() => EditFocused(text => text.Redo(), biography => biography.Redo()));
        var cut = new RelayCommand(() => EditFocused(text => text.Cut(), biography => biography.Cut()));
        var copy = new RelayCommand(() => EditFocused(text => text.Copy(), biography => biography.Copy()));
        var paste = new RelayCommand(() => EditFocused(text => text.Paste(), biography => biography.Paste()));
        var selectAll = new RelayCommand(() => EditFocused(text => text.SelectAll(), biography => biography.SelectAll()));
        var file = new (string, ICommand, KeyGesture?)[]
        {
            ("Indlæs GEDCOM…", model.SelectGedcomFileCommand, new(Key.O, modifier)),
            ("Kontrollér GEDCOM…", model.ShowGedcomValidationCommand, null),
            ("Gem alle", model.SaveAllCommand, new(Key.S, modifier)),
            ("Gem version…", model.CommitCommand, null),
            ("Eksportér biografier…", export, null),
            ("Versionshistorik…", model.ShowVersionHistoryCommand, null),
            ("Anvend skabelon…", model.ApplyBiographyTemplateCommand, null),
            ("Indstillinger…", model.OpenSettingsCommand, new(Key.OemComma, modifier)),
            ("Luk", close, null),
        };
        var edit = new (string, ICommand, KeyGesture?)[]
        {
            ("Fortryd", undo, new(Key.Z, modifier)),
            ("Gentag", redo, new(mac ? Key.Z : Key.Y, mac ? modifier | KeyModifiers.Shift : modifier)),
            ("Klip", cut, new(Key.X, modifier)),
            ("Kopiér", copy, new(Key.C, modifier)),
            ("Indsæt", paste, new(Key.V, modifier)),
            ("Markér alt", selectAll, new(Key.A, modifier)),
        };
        var help = new (string, ICommand, KeyGesture?)[]
        {
            ("Introduktion", model.ShowIntroductionCommand, null),
            ("Om", model.ShowAboutCommand, null),
            ("Markdown-hjælp", model.ShowMarkdownCheatSheetCommand, null),
            ("Hjælp til skabeloner", model.ShowTemplateCheatSheetCommand, null),
            ("Introduktion til GEDCOM", model.ShowGedcomHelpCommand, null),
            ("Ollama-log…", new RelayCommand(() => ShowOllamaLog(model)), null),
        };

        if (mac)
        {
            var native = new NativeMenu();
            if (Application.Current is { } app)
            {
                var appMenu = NativeMenu.GetMenu(app);
                if (appMenu is null)
                {
                    appMenu = new NativeMenu();
                    NativeMenu.SetMenu(app, appMenu);
                }
                var settings = appMenu.Items.OfType<NativeMenuItem>()
                    .FirstOrDefault(item => item.Header == "Indstillinger…");
                if (settings is null)
                {
                    settings = new NativeMenuItem { Header = "Indstillinger…", Gesture = new KeyGesture(Key.OemComma, modifier) };
                    appMenu.Items.Insert(0, settings);
                }
                settings.Command = model.OpenSettingsCommand;
            }
            AddNativeGroup(native, "Fil", file.Where(item => item.Item1 != "Indstillinger…").ToArray());
            AddNativeGroup(native, "Rediger", edit);
            AddNativeGroup(native, "Hjælp", help);
            NativeMenu.SetMenu(this, native);
            WindowMenu.IsVisible = false;
        }
        else
        {
            WindowMenu.Items.Clear();
            KeyBindings.Clear();
            AddWindowGroup("_Fil", file);
            AddWindowGroup("_Rediger", edit);
            AddWindowGroup("_Hjælp", help);
            foreach (var (_, command, gesture) in file)
                if (gesture is not null) KeyBindings.Add(new KeyBinding { Gesture = gesture, Command = command });
        }
    }

    private void ShowOllamaLog(MainWindowViewModel model)
    {
        if (_ollamaLogWindow is not null)
        {
            _ollamaLogWindow.Activate();
            return;
        }

        var window = new OllamaDebugLogWindow(model.OllamaLog);
        _ollamaLogWindow = window;
        window.Closed += (_, _) => _ollamaLogWindow = null;
        window.Show(this);
    }

    private void AddWindowGroup(string title, (string Label, ICommand Command, KeyGesture? Gesture)[] entries)
    {
        var group = new MenuItem { Header = title };
        foreach (var (label, command, gesture) in entries)
            group.Items.Add(new MenuItem { Header = label, Command = command, InputGesture = gesture });
        WindowMenu.Items.Add(group);
    }

    private static void AddNativeGroup(NativeMenu parent, string title, (string Label, ICommand Command, KeyGesture? Gesture)[] entries)
    {
        var menu = new NativeMenu();
        foreach (var (label, command, gesture) in entries)
            menu.Items.Add(new NativeMenuItem { Header = label, Command = command, Gesture = gesture });
        parent.Items.Add(new NativeMenuItem { Header = title, Menu = menu });
    }

    private void RememberTextFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source == BiographyEditor.TextArea || e.Source == BiographyEditor)
            _lastTextEditor = BiographyEditor;
        else if (e.Source is TextBox textBox) _lastTextEditor = textBox;
        else if (e.Source is Control control && control is not MenuItem && control is not Menu)
            _lastTextEditor = null;
    }

    private void EditFocused(Action<TextBox> editText, Action<BiographyMarkdownEditor> editBiography)
    {
        if (_lastTextEditor is TextBox textBox) editText(textBox);
        else if (_lastTextEditor is BiographyMarkdownEditor biography) editBiography(biography);
    }
}
