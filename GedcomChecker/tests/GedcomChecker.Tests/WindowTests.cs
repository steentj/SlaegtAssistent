using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using GedcomChecker.App.ViewModels;
using GedcomChecker.App.Views;
using GedcomChecker.Core;
using Xunit;

namespace GedcomChecker.Tests;

public sealed class WindowTests
{
    private static readonly Lazy<HeadlessUnitTestSession> Session = new(
        () => HeadlessUnitTestSession.StartNew(typeof(WindowTests)));

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>()
        .UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    [Fact]
    public Task FanerFilkontekstOgSprogskiftVirkerIÅbentVindue() => Session.Value.Dispatch(async () =>
    {
        var dialogs = new TestFiles();
        var workspace = new WorkspaceViewModel(dialogs);
        var window = new MainWindow { DataContext = workspace };
        window.Show();
        try
        {
            await workspace.OpenCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            window.FindControl<Button>("OpenButton")!.Content.Should().Be("Åbn…");
            window.GetVisualDescendants().OfType<ValidationView>().Single().IsVisible.Should().BeTrue();
            workspace.Status.Should().Contain("fejl.ged").And.Contain("GEDCOM 5.5.1");

            await workspace.ShowInFileCommand.ExecuteAsync(null);
            dialogs.PreviewLine.Should().Be(workspace.SelectedFinding!.Finding.Line);
            await workspace.CopyReferenceCommand.ExecuteAsync(null);
            dialogs.Clipboard.Should().Contain("fejl.ged").And.Contain("linje");
            Capture(window, "validation");

            Click(window, window.FindControl<ToggleButton>("AdvisorTab")!);
            window.GetVisualDescendants().OfType<AdvisorView>().Single().IsVisible.Should().BeTrue();
            var advisor = window.GetVisualDescendants().OfType<AdvisorView>().Single();
            var strictness = advisor.FindControl<ComboBox>("StrictnessPicker")!;
            strictness.SelectedIndex.Should().Be((int)Strictness.Normal);
            strictness.SelectedIndex = (int)Strictness.Pedantic;
            Dispatcher.UIThread.RunJobs();
            workspace.Advice.Should().HaveCountGreaterThanOrEqualTo(10);
            workspace.SelectedVariant.Should().NotBeNull();
            Capture(window, "advisor");

            Click(window, window.FindControl<ToggleButton>("CompletenessTab")!);
            window.GetVisualDescendants().OfType<CompletenessView>().Single().IsVisible.Should().BeTrue();
            workspace.People.Should().HaveCount(4);
            var before = workspace.SelectedPerson!.Value;
            workspace.ScoreToggles.Single(toggle => toggle.Category == ScoreCategory.Identity).Enabled = false;
            workspace.SelectedPerson!.Value.Should().NotBe(before);
            Capture(window, "completeness");

            Click(window, window.FindControl<ToggleButton>("EnglishButton")!);
            window.FindControl<Button>("OpenButton")!.Content.Should().Be("Open…");
            strictness.SelectedIndex.Should().Be((int)Strictness.Pedantic);
            workspace.Status.Should().Contain("lines");
            window.GetVisualDescendants().OfType<CompletenessView>().Single().IsVisible.Should().BeTrue();
            Click(window, window.FindControl<ToggleButton>("ValidationTab")!);
            Capture(window, "english");

            var exportButton = window.FindControl<Button>("ExportButton")!;
            Click(window, exportButton);
            var flyout = (MenuFlyout)exportButton.Flyout!;
            flyout.IsOpen.Should().BeTrue();
            var json = flyout.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "JSON report (.json)"));
            var command = json.Command.Should().BeAssignableTo<IAsyncRelayCommand>().Subject;
            await command.ExecuteAsync(null);
            try
            {
                (await File.ReadAllTextAsync(dialogs.ExportPath)).Should().Contain("RuleId").And.Contain("SYN-005");
            }
            finally
            {
                File.Delete(dialogs.ExportPath);
                flyout.Hide();
            }
        }
        finally
        {
            window.Close();
        }
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task MenulinjenÅbnerGedcomOgViserIntroduktionenPåBeggeSprog() => Session.Value.Dispatch(async () =>
    {
        var workspace = new WorkspaceViewModel(new TestFiles());
        var window = new MainWindow { DataContext = workspace };
        window.Show();
        try
        {
            Application.Current!.Name.Should().Be("GedCom Validator");
            NativeMenuItem[]? menus = null;
            Menu? windowMenu = null;
            if (OperatingSystem.IsMacOS())
            {
                menus = NativeMenu.GetMenu(window)!.Items.OfType<NativeMenuItem>().ToArray();
                menus.Select(menu => menu.Header).Should().Equal("Fil", "Vis", "Hjælp");
                var fileActions = menus[0].Menu!.Items.OfType<NativeMenuItem>().Where(item => item is not NativeMenuItemSeparator).ToArray();
                fileActions[0].Header.Should().Be("Åben GedCom…");
                fileActions[0].Gesture.Should().Be(new KeyGesture(Key.O, KeyModifiers.Meta));
                fileActions[1].Gesture.Should().Be(new KeyGesture(Key.R, KeyModifiers.Meta));
                fileActions[1].Command!.CanExecute(null).Should().BeFalse();
                fileActions[2].IsEnabled.Should().BeFalse();
                await fileActions[0].Command.Should().BeAssignableTo<IAsyncRelayCommand>().Subject.ExecuteAsync(null);
                fileActions[2].IsEnabled.Should().BeTrue();
                var tabs = menus[1].Menu!.Items.OfType<NativeMenuItem>().ToArray();
                tabs[2].Gesture.Should().Be(new KeyGesture(Key.D3, KeyModifiers.Meta));
                tabs[2].Command!.Execute(null);
                tabs[2].IsChecked.Should().BeTrue();
                tabs[0].IsChecked.Should().BeFalse();

                var help = menus[2].Menu!.Items.OfType<NativeMenuItem>().Single();
                help.Command!.Execute(null);
                help.Command.Execute(null);
            }
            else
            {
                windowMenu = window.FindControl<Menu>("WindowMenu")!;
                windowMenu.Items.OfType<MenuItem>().Select(menu => menu.Header).Should().Equal("Fil", "Vis", "Hjælp");
                var fileActions = ((MenuItem)windowMenu.Items[0]!).Items.OfType<MenuItem>().ToArray();
                await fileActions[0].Command.Should().BeAssignableTo<IAsyncRelayCommand>().Subject.ExecuteAsync(null);
                var help = ((MenuItem)windowMenu.Items[2]!).Items.OfType<MenuItem>().Single();
                help.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            }

            workspace.Status.Should().Contain("fejl.ged");
            var introduction = window.OwnedWindows.OfType<IntroductionWindow>().Should().ContainSingle().Subject;
            if (OperatingSystem.IsMacOS())
                NativeMenu.GetMenu(introduction).Should().BeSameAs(NativeMenu.GetMenu(window));
            introduction.Title.Should().Be("Kom i gang med GedCom Validator");
            introduction.GetVisualDescendants().OfType<TextBlock>().Should()
                .Contain(text => text.Text == "Hvad er en GEDCOM-fil?");
            Capture(introduction, "introduction");

            workspace.SwitchEnglishCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            if (menus is not null)
                menus.Select(menu => menu.Header).Should().Equal("File", "View", "Help");
            if (windowMenu is not null)
                windowMenu.Items.OfType<MenuItem>().Select(menu => menu.Header).Should().Equal("File", "View", "Help");
            introduction.Title.Should().Be("Getting started with GedCom Validator");
            introduction.GetVisualDescendants().OfType<TextBlock>().Should()
                .Contain(text => text.Text == "What is a GEDCOM file?");
        }
        finally
        {
            window.Close();
        }
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task VersionsvælgerenFølgerFilenOgBevarerManueltValgVedGenvalidering() =>
        Session.Value.Dispatch(async () =>
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".ged");
            var workspace = new WorkspaceViewModel(new TestFiles { InputPath = path });
            var window = new MainWindow { DataContext = workspace };
            window.Show();
            try
            {
                var picker = window.GetVisualDescendants().OfType<ValidationView>().Single()
                    .FindControl<ComboBox>("VersionPicker")!;
                picker.IsEnabled.Should().BeFalse();

                await File.WriteAllTextAsync(path, "0 HEAD\n1 GEDC\n2 VERS 7.0.18\n0 TRLR\n");
                await workspace.OpenCommand.ExecuteAsync(null);
                picker.SelectedItem.Should().Be("7.0");
                workspace.Status.Should().Contain("GEDCOM 7.0.18").And.NotContain("kontrolleret som");
                picker.IsEnabled.Should().BeTrue();

                await File.WriteAllTextAsync(path, "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 TRLR\n");
                await workspace.RecheckCommand.ExecuteAsync(null);
                picker.SelectedItem.Should().Be("5.5.1");

                var finished = new TaskCompletionSource();
                void SignalCompletion(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
                {
                    if (e.PropertyName == nameof(WorkspaceViewModel.Busy) && !workspace.Busy)
                        finished.TrySetResult();
                }

                workspace.PropertyChanged += SignalCompletion;
                try
                {
                    picker.SelectedItem = "5.5";
                    await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
                }
                finally
                {
                    workspace.PropertyChanged -= SignalCompletion;
                }

                await workspace.RecheckCommand.ExecuteAsync(null);
                picker.SelectedItem.Should().Be("5.5");
                workspace.Status.Should().Contain("kontrolleret som 5.5");

                await workspace.OpenCommand.ExecuteAsync(null);
                picker.SelectedItem.Should().Be("5.5.1");
                workspace.Status.Should().NotContain("kontrolleret som");
            }
            finally
            {
                window.Close();
                File.Delete(path);
            }
            return true;
        }, CancellationToken.None);

    [Fact]
    public Task GentagneFundFoldesUdSomValgbarePoster() => Session.Value.Dispatch(async () =>
    {
        const int repeatCount = 1826;
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".ged");
        var files = new TestFiles { InputPath = path };
        var workspace = new WorkspaceViewModel(files) { FindingFilter = 1, SeverityFilter = 1 };
        var window = new MainWindow { DataContext = workspace };
        window.Show();

        try
        {
            var gedcom = new StringBuilder("0 HEAD\n1 GEDC\n2 VERS 7.0.18\n");
            for (var item = 1; item <= repeatCount; item++)
                gedcom.Append($"0 @I{item}@ INDI\n1 BIRT\n2 CREA\n");
            gedcom.Append("0 @I2000@ INDI\n1 DEAT\n2 CREA\n0 TRLR\n");
            await File.WriteAllTextAsync(path, gedcom.ToString());
            await workspace.OpenCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var validation = window.GetVisualDescendants().OfType<ValidationView>().Single();
            var list = validation.FindControl<ListBox>("FindingList")!;
            workspace.FindingEntries.Should().HaveCount(2);
            var group = workspace.FindingEntries[0];
            group.Message.Should().Contain("CREA kan ikke stå under BIRT");
            group.CountLabel.Should().Be("1.826 fund");
            group.IsExpanded.Should().BeFalse();
            workspace.FindingEntries[1].IsGroup.Should().BeFalse();
            workspace.SeverityFilters[1].Count.Should().Be("1.827");
            workspace.SelectedFinding.Should().BeNull();
            workspace.HasFindingLine.Should().BeFalse();
            workspace.ShowInFileCommand.CanExecute(null).Should().BeFalse();

            var arrow = list.GetVisualDescendants().OfType<ToggleButton>()
                .Single(button => button.Classes.Contains("findingDisclosure") && button.IsVisible);
            AutomationProperties.GetName(arrow).Should().StartWith("Fold 1.826 fund ud.");
            Click(window, arrow);
            group.IsExpanded.Should().BeTrue();
            workspace.FindingEntries.Should().HaveCount(2 + repeatCount);
            var second = workspace.FindingEntries[2];
            second.IsOccurrence.Should().BeTrue();
            second.Xref.Should().Be("@I2@");
            second.Message.Should().Be("2 CREA");
            list.SelectedItem = second;
            workspace.SelectedFinding!.Finding.RecordXref.Should().Be("@I2@");
            workspace.HasFindingLine.Should().BeTrue();
            window.GetVisualDescendants().OfType<SelectableTextBlock>()
                .Should().Contain(block => block.IsVisible && block.Text!.Contains("INDI → BIRT → CREA"));
            workspace.SelectedFinding.Context.Should().ContainSingle(line => line.IsSelected && line.Text == "2 CREA");
            await workspace.ShowInFileCommand.ExecuteAsync(null);
            files.PreviewLine.Should().Be(workspace.SelectedFinding.Finding.Line);
            Capture(window, "findings-expanded");
            list.GetVisualDescendants().OfType<ListBoxItem>().Count().Should().BeLessThan(100);

            workspace.SeverityFilter = 2;
            workspace.FindingEntries.Should().BeEmpty();
            workspace.SeverityFilter = 1;
            workspace.SwitchEnglishCommand.Execute(null);
            group = workspace.FindingEntries[0];
            group.IsExpanded.Should().BeTrue();
            group.CountLabel.Should().Be("1,826 findings");

            list.SelectedItem = group;
            Dispatcher.UIThread.RunJobs();
            Capture(window, "findings-keyboard");
            var groupRow = list.ContainerFromIndex(0);
            groupRow.Should().NotBeNull();
            AutomationProperties.GetName(groupRow!).Should().Contain("1,826 findings");
            groupRow!.Focus().Should().BeTrue();
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            group.IsExpanded.Should().BeFalse();
            workspace.FindingEntries.Should().HaveCount(2);

            await workspace.ExportJsonCommand.ExecuteAsync(null);
            using var report = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(files.ExportPath));
            report.RootElement.GetProperty("Findings").EnumerateArray()
                .Count(finding => finding.GetProperty("Severity").GetString() == "Error").Should().Be(repeatCount + 1);
        }
        finally
        {
            window.Close();
            File.Delete(path);
            File.Delete(files.ExportPath);
        }
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task TomtilstandeFiltreOgDetaljerVirkerVedMindsteVindue() => Session.Value.Dispatch(async () =>
    {
        var files = new TestFiles();
        var workspace = new WorkspaceViewModel(files);
        var window = new MainWindow { DataContext = workspace, Width = 1000, Height = 650 };
        window.Show();
        try
        {
            var start = window.FindControl<Button>("StartOpenButton")!;
            start.IsEffectivelyVisible.Should().BeTrue();
            window.FindControl<Button>("OpenButton")!.IsEffectivelyVisible.Should().BeFalse();
            Capture(window, "start");
            Click(window, start);
            await workspace.OpenCommand.ExecutionTask!;
            Dispatcher.UIThread.RunJobs();

            var validation = window.GetVisualDescendants().OfType<ValidationView>().Single();
            validation.CompactResults.Should().BeTrue();
            var results = validation.FindControl<Grid>("ResultsPanel")!;
            var initialWidth = results.Bounds.Width;
            var splitter = validation.GetVisualDescendants().OfType<GridSplitter>().Single();
            splitter.Focus().Should().BeTrue();
            window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            var resizedWidth = results.Bounds.Width;
            resizedWidth.Should().BeLessThan(initialWidth);
            var details = validation.FindControl<ToggleButton>("DetailsToggle")!;
            Click(window, details);
            results.Bounds.Width.Should().BeGreaterThan(initialWidth);
            validation.CompactResults.Should().BeFalse();
            Click(window, details);
            results.Bounds.Width.Should().Be(resizedWidth);

            foreach (var category in new[] { 1, 2 })
            {
                workspace.FindingFilter = category;
                workspace.SeverityFilter = 2;
                var occurrences = workspace.FindingEntries.Sum(entry => entry.IsGroup ? int.Parse(entry.CountLabel.Split(' ')[0], System.Globalization.NumberStyles.Number, workspace.Texts.Culture) : 1);
                workspace.SeverityFilters[2].Count.Should().Be(occurrences.ToString("N0", workspace.Texts.Culture));
            }
            workspace.SyntaxEnabled = workspace.SemanticEnabled = false;
            workspace.FindingPrompt.Should().Be("Ingen fund matcher filtrene.");
            workspace.CanClearFindingFilters.Should().BeTrue();
            workspace.ClearFindingFiltersCommand.Execute(null);
            workspace.FindingEntries.Should().NotBeEmpty();
            workspace.FindingFilters[0].AccessibleLabel.Should().StartWith("Alle fund, ");

            workspace.SwitchEnglishCommand.Execute(null);
            workspace.FindingFilters[0].AccessibleLabel.Should().StartWith("All findings, ");
            var filterList = validation.GetVisualDescendants().OfType<ListBox>()
                .First(list => Equals(list.ItemsSource, workspace.FindingFilters));
            AutomationProperties.GetName(filterList.ContainerFromIndex(0)!)
                .Should().Be(workspace.FindingFilters[0].AccessibleLabel);
            Capture(window, "english-minimum");
            window.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
            Capture(window, "english-minimum-dark");

            workspace.SelectAdviceCommand.Execute(null);
            workspace.TopicFilter = 1;
            workspace.CanShowAllAdvice.Should().BeTrue();
            workspace.ShowAllAdviceCommand.Execute(null);
            workspace.StrictnessIndex.Should().Be((int)Strictness.Pedantic);
            workspace.Advice.Should().NotBeEmpty();

            workspace.SelectCompletenessCommand.Execute(null);
            workspace.Search = "xxx-søgning";
            var completeness = window.GetVisualDescendants().OfType<CompletenessView>().Single();
            Dispatcher.UIThread.RunJobs();
            Click(window, completeness.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, "Clear Search")));
            workspace.Search.Should().BeEmpty();
            completeness.FindControl<TextBox>("PersonSearch")!.IsFocused.Should().BeTrue();

            workspace.SelectValidationCommand.Execute(null);
            var loading = workspace.LoadAsync(Path.Combine(AppContext.BaseDirectory, "testdata", "ren.ged"));
            workspace.IsProcessing.Should().BeTrue();
            workspace.Status.Should().Contain("fejl.ged");
            await loading;
            workspace.IsProcessing.Should().BeFalse();
            workspace.Status.Should().Contain("ren.ged");
            workspace.StatusNote.Should().Be("Analysis complete.");
            workspace.FindingPrompt.Should().Be("No validation findings.");
            workspace.CanClearFindingFilters.Should().BeFalse();
            await workspace.LoadAsync(files.InputPath + ".mangler");
            workspace.Status.Should().Contain("ren.ged");
            workspace.StatusNote.Should().Be(workspace.Texts["ReadFailed"]);
        }
        finally
        {
            window.Close();
        }
        return true;
    }, CancellationToken.None);

    [Fact]
    public async Task OptagetEksportnavnKanPrøvesIgenMedSammeObservationer()
    {
        var original = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv");
        var replacement = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv");
        var files = new TestFiles();
        files.SavePaths.Enqueue(original);
        files.SavePaths.Enqueue(replacement);
        var workspace = new WorkspaceViewModel(files);
        try
        {
            await File.WriteAllTextAsync(original, "Bevar indhold");
            await workspace.OpenCommand.ExecuteAsync(null);
            workspace.StrictnessIndex = (int)Strictness.Pedantic;
            workspace.TopicFilter = 1;
            workspace.SelectedVariant = workspace.Variants.Single(row => row.Variant.LabelKey == "CensusEvent");
            await workspace.ChecklistCsvCommand.ExecuteAsync(null);
            workspace.HasExportCollision.Should().BeTrue();
            workspace.RetryExportCommand.CanExecute(null).Should().BeTrue();
            (await File.ReadAllTextAsync(original)).Should().Be("Bevar indhold");

            workspace.TopicFilter = 0;
            await workspace.RetryExportCommand.ExecuteAsync(null);
            workspace.HasExportCollision.Should().BeFalse();
            var checklist = await File.ReadAllTextAsync(replacement);
            checklist.Should().Contain("RÅD-001").And.Contain("1 CENS").And.NotContain("1 EVEN");
            System.Text.RegularExpressions.Regex.Matches(checklist, ""","RÅD-\d{3}",""")
                .Select(match => match.Value).Should().NotBeEmpty().And.OnlyContain(value => value.Contains("RÅD-001"));
        }
        finally
        {
            File.Delete(original);
            File.Delete(replacement);
        }
    }

    private static void Click(Window window, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
        window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Capture(Window window, string name)
    {
        using var frame = window.CaptureRenderedFrame();
        frame.Should().NotBeNull();
        if (Environment.GetEnvironmentVariable("GEDCOM_TEST_FRAMES") is { } folder)
            frame!.Save(Path.Combine(folder, name + ".png"), PngBitmapEncoderOptions.Default);
    }

    private sealed class TestFiles : IWorkspaceFiles
    {
        public string InputPath { get; init; } = Path.Combine(AppContext.BaseDirectory, "testdata", "fejl.ged");
        public int? PreviewLine { get; private set; }
        public string Clipboard { get; private set; } = "";
        public Queue<string?> SavePaths { get; } = new();
        public string ExportPath { get; } = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");

        public Task<string?> OpenAsync(Texts texts) =>
            Task.FromResult<string?>(InputPath);

        public Task<string?> SaveAsync(Texts texts, string title, string suggestedName, ExportFormat format) =>
            Task.FromResult(SavePaths.TryDequeue(out var path) ? path : format == ExportFormat.Json ? ExportPath : null);

        public Task CopyAsync(string text)
        {
            Clipboard = text;
            return Task.CompletedTask;
        }

        public Task ShowDocumentAsync(Texts texts, GedcomDocument document, string fileName, int line)
        {
            PreviewLine = line;
            return Task.CompletedTask;
        }
    }
}
