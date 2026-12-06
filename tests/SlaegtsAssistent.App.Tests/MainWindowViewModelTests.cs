using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GedcomChecker.Presentation.ViewModels;
using GedcomChecker.Presentation.Views;
using SlaegtsAssistent.App.Views;
using FluentAssertions;
using SlaegtsAssistent.App.Services;
using SlaegtsAssistent.App.ViewModels;
using SlaegtsAssistent.Core.Biography;
using SlaegtsAssistent.Core.Domain;
using SlaegtsAssistent.Core.Gedcom;
using System.Threading.Tasks;

namespace SlaegtsAssistent.App.Tests;

public partial class MainWindowViewModelTests
{
    [Fact]
    public async Task ApplyTemplate_ShouldRollBackEarlierWritesWhenLaterWriteFails()
    {
        using var gedcom = CreateTwoPersonGedcomFile();
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var settings = new RecordingApplicationSettingsService(new AppSettings { DefaultMarkdownOutputFolder = folder });
            new MarkdownBiographyExportService(settings).WriteBiographies(new GedcomLoader().Load(gedcom.Path), folder);
            var original = SnapshotFiles(folder);
            var viewModel = CreateViewModel(settingsService: settings,
                markdownFileStore: new FailingSecondWriteFileStore(),
                markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
                gedcomDifferenceDialogService: new ChoosingGedcomDifferenceDialogService(true));
            var templatePath = Path.Combine(folder, "ny.slaegtskabelon");
            var model = BiographyTemplateEditorModel.CreateDefault();
            new TemplateEditorStorageService().Save(templatePath, new(model.Version, model.Blocks.Select(block =>
                block.Type == BiographyTemplateBlockType.Facts ? block with { Heading = "Mine fakta" } : block).ToArray()));
            viewModel.GlobalBiographyTemplatePath = templatePath;

            await viewModel.ApplyBiographyTemplateCommand.ExecuteAsync(null);

            viewModel.ErrorMessage.Should().Contain("Simuleret skrivefejl");
            viewModel.IsImporting.Should().BeFalse();
            foreach (var entry in original)
            {
                File.ReadAllBytes(Path.Combine(folder, entry.Key)).Should().Equal(entry.Value);
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task ApplyTemplate_ShouldWorkAfterRestartWithoutGedcomAndPreserveBaseline(bool? approve)
    {
        using var gedcom = CreateTwoPersonGedcomFile();
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var templatePath = Path.Combine(folder, "person.slaegtskabelon");
            var settings = new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = folder,
                GlobalBiographyTemplatePath = templatePath,
            });
            var model = BiographyTemplateEditorModel.CreateDefault();
            var storage = new TemplateEditorStorageService();
            storage.Save(templatePath, model);
            var tree = new GedcomLoader().Load(gedcom.Path);
            new MarkdownBiographyExportService(settings).WriteBiographies(tree, folder);
            foreach (var documentPath in Directory.GetFiles(folder, "*.md"))
            {
                File.AppendAllText(documentPath, "\nMin egen tekst.\n");
            }
            var snapshotStore = new FileSystemGedcomSnapshotStore();
            snapshotStore.Save(folder, gedcom.Path, tree);
            var original = SnapshotFiles(folder);
            storage.Save(templatePath, new(model.Version, model.Blocks.Select(block =>
                block.Type == BiographyTemplateBlockType.Facts ? block with { Heading = "Mine fakta" } : block).ToArray()));
            File.Delete(gedcom.Path);
            var loader = new RecordingGedcomLoader(_ => throw new InvalidOperationException("GEDCOM må ikke genindlæses."));
            var dialog = approve.HasValue ? new ChoosingGedcomDifferenceDialogService(approve.Value) : null;
            var viewModel = CreateViewModel(
                gedcomLoader: loader,
                settingsService: settings,
                markdownFileStore: new FileSystemMarkdownFileStore(),
                markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
                gedcomDifferenceDialogService: (IGedcomDifferenceDialogService?)dialog ?? new RecordingGedcomDifferenceDialogService());

            viewModel.ApplyBiographyTemplateCommand.CanExecute(null).Should().BeTrue();
            await viewModel.ApplyBiographyTemplateCommand.ExecuteAsync(null);

            loader.Calls.Should().Be(0);
            viewModel.ErrorMessage.Should().BeNull();
            foreach (var entry in original)
            {
                var entryPath = Path.Combine(folder, entry.Key);
                if (entry.Key.EndsWith(".md", StringComparison.Ordinal) && approve == true)
                {
                    var previous = BiographyDocumentParser.Parse(System.Text.Encoding.UTF8.GetString(entry.Value));
                    var current = BiographyDocumentParser.Parse(File.ReadAllText(entryPath));
                    current.Body.Should().Contain("## Mine fakta").And.Contain("Min egen tekst.");
                    current.Metadata!.SyncBaseline.Should().BeEquivalentTo(previous.Metadata!.SyncBaseline);
                    current.Metadata.GedcomBaselineHash.Should().Be(previous.Metadata.GedcomBaselineHash);
                }
                else if (entryPath != templatePath)
                {
                    File.ReadAllBytes(entryPath).Should().Equal(entry.Value);
                }
            }
            if (approve == true)
            {
                await viewModel.ApplyBiographyTemplateCommand.ExecuteAsync(null);
                viewModel.ImportPhaseText.Should().Be("Skabelonen er allerede anvendt");
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public async Task ApplyTemplate_ShouldKeepUnsavedEditorTextUnsavedAndNotWriteItToDisk()
    {
        using var gedcom = CreateTwoPersonGedcomFile();
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var settings = new RecordingApplicationSettingsService(new AppSettings { DefaultMarkdownOutputFolder = folder });
            var tree = new GedcomLoader().Load(gedcom.Path);
            new MarkdownBiographyExportService(settings).WriteBiographies(tree, folder);
            var viewModel = CreateViewModel(settingsService: settings,
                markdownFileStore: new FileSystemMarkdownFileStore(),
                markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
                gedcomDifferenceDialogService: new ChoosingGedcomDifferenceDialogService(true));
            viewModel.SelectedPerson = viewModel.People.First();
            var editor = viewModel.Editor!;
            editor.MarkdownText += "\nUgemt og uerstattelig tekst.";
            var path = viewModel.SelectedPerson!.MarkdownFilePath;
            var original = File.ReadAllBytes(path);
            var templatePath = Path.Combine(folder, "ny.slaegtskabelon");
            var model = BiographyTemplateEditorModel.CreateDefault();
            new TemplateEditorStorageService().Save(templatePath, new(model.Version, model.Blocks.Select(block =>
                block.Type == BiographyTemplateBlockType.Facts ? block with { Heading = "Mine fakta" } : block).ToArray()));
            viewModel.GlobalBiographyTemplatePath = templatePath;

            await viewModel.ApplyBiographyTemplateCommand.ExecuteAsync(null);

            viewModel.ErrorMessage.Should().BeNull();
            viewModel.Editor.Should().BeSameAs(editor);
            editor.MarkdownText.Should().Contain("## Mine fakta").And.Contain("Ugemt og uerstattelig tekst.");
            editor.IsDirty.Should().BeTrue();
            File.ReadAllBytes(path).Should().Equal(original);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SavedEditorModel_ShouldRequireCandidateApprovalAndPreserveFreeText(bool approve)
    {
        using var gedcom = CreateTemporaryGedcomFile(
            "0 HEAD", "1 CHAR UTF-8", "0 @I1@ INDI", "1 NAME Anna /Jensen/", "0 TRLR");
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "skabelon.json");
            var model = BiographyTemplateEditorModel.CreateDefault();
            var storage = new TemplateEditorStorageService();
            storage.Save(path, model);
            var settings = new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = folder,
                GlobalBiographyTemplatePath = path,
            });
            var tree = new GedcomLoader().Load(gedcom.Path);
            var export = new MarkdownBiographyExportService(settings);
            export.WriteBiographies(tree, folder);
            var documentPath = Path.Combine(folder, BiographyFileNameGenerator.Generate(tree.People.Single()));
            var original = File.ReadAllText(documentPath).Replace(
                "_Skriv den fulde livshistorie her._", "Min egen uerstattelige biografitekst.");
            File.WriteAllText(documentPath, original);

            storage.Save(path, new BiographyTemplateEditorModel(model.Version,
                model.Blocks.Select(block => block.Type == BiographyTemplateBlockType.Facts
                    ? block with { Heading = "Mine fakta" } : block).ToArray()));
            File.ReadAllText(documentPath).Should().Be(original);
            var dialog = new ChoosingGedcomDifferenceDialogService(approve);
            var viewModel = CreateViewModel(
                gedcomFilePickerService: new FakeGedcomFilePickerService(gedcom.Path),
                settingsService: settings,
                markdownBiographyExportService: export,
                markdownFileStore: new FileSystemMarkdownFileStore(),
                markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
                gedcomDifferenceDialogService: dialog);

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            dialog.LastDifferences.Should().Contain(item => item.StructuredDifference != null &&
                item.StructuredDifference.Causes.HasFlag(BiographyDifferenceCause.Template));
            var current = File.ReadAllText(documentPath);
            current.Should().Contain("Min egen uerstattelige biografitekst.");
            if (approve)
            {
                viewModel.ErrorMessage.Should().BeNull();
                current.Should().Contain("## Mine fakta");
            }
            else
            {
                viewModel.ErrorMessage.Should().Contain("uændrede");
                current.Should().Be(original);
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void PersonNavigation_SwitchesEditorPreservesUnsavedTextAndRejectsStaleTargets()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var first = new Person("@I1@") { FullName = "Anna" };
            var second = new Person("@I2@") { FullName = "Bo" };
            var generator = new BiographyTemplateMarkdownGenerator();
            var firstPath = Path.Combine(folder, "anna.md");
            var secondPath = Path.Combine(folder, "bo.md");
            File.WriteAllText(firstPath, generator.Generate(first).Replace("_Skriv den fulde livshistorie her._", "[Bo](bo.md)"));
            File.WriteAllText(secondPath, generator.Generate(second).Replace("_Skriv den fulde livshistorie her._", "[Anna](anna.md)"));
            var viewModel = CreateViewModel(
                settingsService: new RecordingApplicationSettingsService(new AppSettings { DefaultMarkdownOutputFolder = folder }),
                markdownFileStore: new FileSystemMarkdownFileStore(),
                markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog());
            viewModel.SelectedPerson = viewModel.People.Single(person => person.RecordId == first.RecordId);
            var firstEditor = viewModel.Editor!;
            firstEditor.IsDirty.Should().BeFalse();
            firstEditor.PersonLinks.Should().ContainSingle().Which.Label.Should().Be("Bo ↗");
            firstEditor.MarkdownText += "\nAnnas ugemte tekst.";
            viewModel.PersonFilterText = "Anna";
            firstEditor.PersonLinks.Single().OpenCommand.Execute(null);
            viewModel.SelectedPerson!.RecordId.Should().Be(second.RecordId);
            viewModel.PersonFilterText.Should().BeEmpty();
            var secondEditor = viewModel.Editor!;
            secondEditor.MarkdownText += "\nBos ugemte tekst.";
            secondEditor.TryNavigateToPerson(new PersonDocumentLink(first.RecordId, "Anna", firstPath).NavigationUri).Should().BeTrue();
            viewModel.Editor.Should().BeSameAs(firstEditor);
            viewModel.Editor!.MarkdownText.Should().Contain("Annas ugemte tekst.");
            viewModel.Editor.IsDirty.Should().BeTrue();
            firstEditor.TryNavigateToPerson(new Uri("slaegt-person://open/ukendt")).Should().BeFalse();
            firstEditor.PersonLinks.Single().OpenCommand.Execute(null);
            viewModel.Editor.Should().BeSameAs(secondEditor);
            secondEditor.MarkdownText.Should().Contain("Bos ugemte tekst.");
            secondEditor.IsDirty.Should().BeTrue();
            var staleLink = secondEditor.PersonLinks.Single();
            File.Delete(firstPath);
            staleLink.OpenCommand.Execute(null);
            viewModel.Editor.Should().BeSameAs(secondEditor);
            viewModel.ErrorMessage.Should().Contain("ikke åbnes");
            File.ReadAllText(secondPath).Should().NotContain("↗").And.NotContain("ugemte");
            secondEditor.SaveCommand.Execute(null);
            File.ReadAllText(secondPath).Should().Contain("Bos ugemte tekst.")
                .And.NotContain("↗").And.NotContain("slaegt-person:");
        }
        finally { Directory.Delete(folder, true); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PersonLinks_RequireCandidateApprovalAndPreserveFreeText(bool approve)
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD", "1 SOUR Test", "1 GEDC", "2 VERS 5.5.1", "1 CHAR UTF-8",
            "0 @I1@ INDI", "1 NAME Far", "0 @I2@ INDI", "1 NAME Barn",
            "0 @F1@ FAM", "1 HUSB @I1@", "1 CHIL @I2@", "0 TRLR");
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var tree = new GedcomLoader().Load(file.Path);
            var original = new Dictionary<string, string>();
            foreach (var person in tree.People)
            {
                var path = Path.Combine(folder, BiographyFileNameGenerator.Generate(person));
                original[path] = new BiographyTemplateMarkdownGenerator().Generate(person)
                    .Replace("_Skriv den fulde livshistorie her._", "Min egen tekst om Far.", StringComparison.Ordinal);
                File.WriteAllText(path, original[path]);
            }

            var settings = new RecordingApplicationSettingsService(new AppSettings { DefaultMarkdownOutputFolder = folder });
            var dialog = new ChoosingGedcomDifferenceDialogService(approve);
            var viewModel = CreateViewModel(
                gedcomFilePickerService: new SequencedGedcomFilePickerService([file.Path, file.Path]),
                settingsService: settings,
                markdownBiographyExportService: new MarkdownBiographyExportService(settings),
                markdownFileStore: new FileSystemMarkdownFileStore(),
                markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
                gedcomDifferenceDialogService: dialog);

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
            dialog.LastDifferences.Should().NotBeEmpty();
            foreach (var entry in original)
            {
                var content = File.ReadAllText(entry.Key);
                content.Should().Contain("Min egen tekst om Far.");
                if (!approve) content.Should().Be(entry.Value);
            }

            if (approve)
            {
                var childPath = Path.Combine(folder, BiographyFileNameGenerator.Generate(tree.FindPerson("@I2@")!));
                File.ReadAllText(childPath).Should().Contain("**Forældre:** [Far](");
                await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
                viewModel.People.Should().OnlyContain(person => person.SyncStatus == BiographySyncStatus.Uændret);
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Constructor_ShouldStartWithEmptyPeopleAndNoSelection()
    {
        var viewModel = CreateViewModel();

        viewModel.People.Should().BeEmpty();
        viewModel.SelectedPerson.Should().BeNull();
        viewModel.ActivePersonText.Should().Be("Ingen person valgt");
        viewModel.ActiveFilePathText.Should().Be("Ingen GEDCOM-fil indlæst");
        viewModel.SaveStatusText.Should().Be("Gemt");
    }

    [Fact]
    public void Constructor_ShouldLoadSavedSettings()
    {
        var settings = new AppSettings
        {
            DefaultGedcomInputFolder = "/tmp/input",
            DefaultMarkdownOutputFolder = "/tmp/output",
        };
        var settingsService = new RecordingApplicationSettingsService(settings);
        var viewModel = CreateViewModel(settingsService: settingsService);

        viewModel.StandardGedcomInputFolder.Should().Be("/tmp/input");
        viewModel.StandardMarkdownOutputFolder.Should().Be("/tmp/output");
    }

    [Fact]
    public void Constructor_ShouldLoadRawGedcomFromPersistedSnapshot()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var familyTree = new GedcomLoader().Load(file.Path);
        var person = familyTree.People.Single();
        Directory.CreateDirectory(outputFolder);
        File.WriteAllText(
            Path.Combine(outputFolder, BiographyFileNameGenerator.Generate(person)),
            new BiographyTemplateMarkdownGenerator().Generate(person));

        var snapshotStore = new FileSystemGedcomSnapshotStore();
        snapshotStore.Save(outputFolder, file.Path, familyTree);
        var viewModel = CreateViewModel(
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
            gedcomSnapshotStore: snapshotStore);

        viewModel.SelectedGedcomFilePath.Should().Be(Path.GetFullPath(file.Path));
        viewModel.People.Should().ContainSingle();
        viewModel.People[0].RawGedcom.Should().Contain("0 @I1@ INDI");
        viewModel.People[0].RawGedcom.Should().Contain("1 NAME Anna /Jensen/");
    }

    [Fact]
    public void Constructor_ShouldExposeSnapshotError_WhenSnapshotIsCorrupt()
    {
        var viewModel = CreateViewModel(
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = "/tmp/output",
            }),
            gedcomSnapshotStore: new ThrowingGedcomSnapshotStore());

        viewModel.ErrorMessage.Should().Be("Kunne ikke indlæse GEDCOM-snapshot: Snapshot er ugyldigt.");
    }

    [Fact]
    public void Constructor_WhenCatalogContainsValidAndDefectiveFiles_ShouldExposeBothWithoutThrowing()
    {
        var folder = CreateBiographyWorkspace("@I1@", "Anna Jensen", "anna.md");
        var defectivePath = Path.Combine(folder, "defekt.md");
        File.WriteAllText(
            defectivePath,
            "---\nformatVersion: 99\nrecordId: \"@I2@\"\n---\n# Defekt\n");

        try
        {
            var viewModel = CreateViewModel(
                settingsService: new RecordingApplicationSettingsService(new AppSettings
                {
                    DefaultMarkdownOutputFolder = folder,
                }),
                markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
                markdownFileStore: new FileSystemMarkdownFileStore());

            viewModel.People.Should().HaveCount(2);
            viewModel.People.Should().Contain(person => person.RecordId == "@I1@");
            var defective = viewModel.People.Single(person => person.MarkdownFilePath == defectivePath);

            var action = () => viewModel.SelectedPerson = defective;

            action.Should().NotThrow();
            viewModel.Editor.Should().BeNull();
            viewModel.ErrorMessage.Should().Contain("Ikke-understøttet formatversion");
            viewModel.ErrorMessage.Should().Contain(defectivePath);
            viewModel.ErrorMessage.Should().Contain("Næste handling");
            File.ReadAllText(defectivePath).Should().Contain("formatVersion: 99");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void SettingSelectedPerson_ShouldRaisePropertyChanged()
    {
        var viewModel = CreateViewModel();
        var selectedPerson = new PersonListItemViewModel("@I1@", "Anna Jensen", "/tmp/anna-jensen.md");
        var raisedPropertyNames = new List<string?>();

        viewModel.PropertyChanged += (_, args) => raisedPropertyNames.Add(args.PropertyName);

        viewModel.SelectedPerson = selectedPerson;

        raisedPropertyNames.Should().Contain(nameof(MainWindowViewModel.SelectedPerson));
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldDoNothing_WhenFileSelectionIsCancelled()
    {
        var picker = new FakeGedcomFilePickerService(null);
        var loader = new RecordingGedcomLoader(path => throw new InvalidOperationException(path));
        var viewModel = CreateViewModel(gedcomFilePickerService: picker, gedcomLoader: loader);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        loader.Calls.Should().Be(0);
        viewModel.People.Should().BeEmpty();
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldUseConfiguredInputFolder_AsSuggestedStartFolder()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var settingsService = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultGedcomInputFolder = "/tmp/start-her",
            DefaultMarkdownOutputFolder = "/tmp/output",
        });
        var picker = new FakeGedcomFilePickerService(file.Path);
        var loader = new RecordingGedcomLoader(path => new GedcomLoader().Load(path));
        var exporter = new RecordingMarkdownBiographyExportService();
        var viewModel = CreateViewModel(
            settingsService: settingsService,
            gedcomFilePickerService: picker,
            gedcomLoader: loader,
            markdownBiographyExportService: exporter);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        picker.LastSuggestedStartFolder.Should().Be("/tmp/start-her");
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldSetInputFolder_FromSelectedGedcomFolder_WhenMissing()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var settingsService = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var picker = new FakeGedcomFilePickerService(file.Path);
        var loader = new RecordingGedcomLoader(path => new GedcomLoader().Load(path));
        var exporter = new RecordingMarkdownBiographyExportService();
        var viewModel = CreateViewModel(
            settingsService: settingsService,
            gedcomFilePickerService: picker,
            gedcomLoader: loader,
            markdownBiographyExportService: exporter);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        viewModel.StandardGedcomInputFolder.Should().Be(Path.GetDirectoryName(file.Path));
        settingsService.SavedSettings.Should().NotBeNull();
        settingsService.SavedSettings!.DefaultGedcomInputFolder.Should().Be(Path.GetDirectoryName(file.Path));
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldRequireOutputFolderBeforeLoading()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var picker = new FakeGedcomFilePickerService(file.Path);
        var folderPicker = new RecordingFolderPickerService(null);
        var loader = new RecordingGedcomLoader(path => new GedcomLoader().Load(path));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: picker,
            folderPickerService: folderPicker,
            gedcomLoader: loader,
            settingsService: new RecordingApplicationSettingsService(new AppSettings()));

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        loader.Calls.Should().Be(0);
        viewModel.ErrorMessage.Should().Be("Du skal vælge en outputmappe til Markdown-filer, før GEDCOM-filen kan indlæses.");
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldLoadPeople_WhenFileIsSelected()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I2@ INDI",
            "1 NAME Bo /Jensen/",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var picker = new FakeGedcomFilePickerService(file.Path);
        var loader = new RecordingGedcomLoader(path => new GedcomLoader().Load(path));
        var exporter = new RecordingMarkdownBiographyExportService();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: picker,
            gedcomLoader: loader,
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownBiographyExportService: exporter);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        loader.Calls.Should().Be(1);
        loader.LastPath.Should().Be(file.Path);
        viewModel.People.Select(person => person.DisplayName)
            .Should()
            .ContainInOrder("Anna Jensen", "Bo Jensen");
        viewModel.SelectedPerson?.DisplayName.Should().Be("Anna Jensen");
        viewModel.ErrorMessage.Should().BeNull();
        viewModel.SelectedGedcomFilePath.Should().Be(file.Path);
        exporter.Calls.Should().Be(1);
        exporter.LastOutputFolder.Should().Be(outputFolder);
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldExposeRawGedcomAndStatusData()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "1 SEX F",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }));

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        viewModel.People.Should().ContainSingle();
        viewModel.People[0].RawGedcom.Should().Contain("0 @I1@ INDI");
        viewModel.People[0].RawGedcom.Should().Contain("1 NAME Anna /Jensen/");
        File.Exists(Path.Combine(
                outputFolder,
                ".slaegtsassistent",
                "gedcom",
                "manifest.json"))
            .Should()
            .BeTrue();
        viewModel.People[0].SyncStatus.Should().Be(BiographySyncStatus.Ny);
        viewModel.People[0].SyncStatusText.Should().Be("Ny");
        viewModel.ActivePersonText.Should().Be("Anna Jensen (@I1@)");
        viewModel.ActiveFilePathText.Should().Contain(Path.GetFileName(file.Path));
        viewModel.SaveStatusText.Should().Be("Gemt");

        viewModel.Editor!.MarkdownText = "# Ændret";

        viewModel.SaveStatusText.Should().Be("Ugemte ændringer");
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldNotReviewNewlyCreatedDocumentsAsChanges()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var differenceDialog = new RecordingGedcomDifferenceDialogService();
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            gedcomDifferenceDialogService: differenceDialog);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        differenceDialog.Calls.Should().Be(1);
        differenceDialog.LastDifferences.Should().BeEmpty();
        viewModel.People.Should().ContainSingle(person =>
            person.SyncStatus == BiographySyncStatus.Ny);
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldTreatSameGedcomAsUnchanged()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "1 SEX F",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var settings = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var differenceDialog = new RecordingGedcomDifferenceDialogService();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: settings,
            gedcomDifferenceDialogService: differenceDialog,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownFileStore: new FileSystemMarkdownFileStore());

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        var filesAfterFirstImport = SnapshotFiles(outputFolder);
        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        differenceDialog.LastDifferences.Should().BeEmpty();
        viewModel.People.Should().ContainSingle(person =>
            person.SyncStatus == BiographySyncStatus.Uændret);
        viewModel.ImportPhaseText.Should().Be("Færdig – ingen ændringer");
        SnapshotFiles(outputFolder).Should().BeEquivalentTo(filesAfterFirstImport);
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldDetectChangeInFieldHiddenByTemplate()
    {
        using var firstFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "1 NOTE Første note",
            "0 TRLR");
        using var secondFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "1 NOTE Ændret notat, som skabelonen ikke viser",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var templatePath = Path.Combine(outputFolder, "uden-notater.slaegtskabelon");
        var standard = BiographyTemplateEditorModel.CreateDefault();
        var template = new BiographyTemplateEditorModel(standard.Version, standard.Blocks.Select(block =>
            block.Type == BiographyTemplateBlockType.Notes
                ? new BiographyTemplateBlock(block.Type, block.IsVisible, block.Heading, block.Presentation,
                    block.Fields.Where(field => field != BiographyTemplateField.PersonNote).ToArray())
                : block).ToArray());
        new TemplateEditorStorageService().Save(templatePath, template);
        var settings = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
            GlobalBiographyTemplatePath = templatePath,
        });
        var dialog = new RecordingGedcomDifferenceDialogService();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new SequencedGedcomFilePickerService([firstFile.Path, secondFile.Path]),
            settingsService: settings,
            gedcomDifferenceDialogService: dialog,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownFileStore: new FileSystemMarkdownFileStore());

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
            var before = File.ReadAllText(viewModel.People.Single().MarkdownFilePath);
            BiographyDocumentParser.Parse(before).Body.Should().NotContain("Første note");
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            dialog.LastDifferences.Should().ContainSingle();
            dialog.LastDifferences[0].Difference.FieldName.Should().Be("Synkroniseringsbaseline");
            dialog.LastDifferences[0].BaselineStatus.Should().Be(BiographyBaselineStatus.Changed);
            var reconciliation = dialog.LastDifferences[0].ReconciliationState;
            reconciliation.Should().NotBeNull();
            reconciliation!.Approved.Should().NotBeNull();
            reconciliation.Imported.Person.Notes
                .Should().ContainSingle("Ændret notat, som skabelonen ikke viser");
            reconciliation.DocumentFacts.FullName.Should().Be("Anna Jensen");
            dialog.LastDifferences[0].Difference.DocumentValue.Should().NotBe(
                dialog.LastDifferences[0].Difference.GedcomValue);
            File.ReadAllText(viewModel.People.Single().MarkdownFilePath).Should().Be(before);
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldImportAndUpdateSharedPersonNotes()
    {
        using var firstFile = CreateTemporaryGedcomFile(
            "0 HEAD", "1 CHAR UTF-8", "0 @I1@ INDI", "1 NAME Anna /Jensen/",
            "1 NOTE @N1@", "0 @N1@ NOTE Første notat", "0 TRLR");
        using var secondFile = CreateTemporaryGedcomFile(
            "0 HEAD", "1 CHAR UTF-8", "0 @I1@ INDI", "1 NAME Anna /Jensen/",
            "1 NOTE @N1@", "0 @N1@ NOTE Ændret notat", "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var settings = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var dialog = new ChoosingGedcomDifferenceDialogService(true);
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new SequencedGedcomFilePickerService([firstFile.Path, secondFile.Path]),
            settingsService: settings,
            gedcomDifferenceDialogService: dialog,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownFileStore: new FileSystemMarkdownFileStore());

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.ErrorMessage.Should().BeNull();
            viewModel.Editor!.MarkdownText.Should().Contain("Person: Første notat");
            viewModel.Editor.MarkdownText = viewModel.Editor.MarkdownText.Replace(
                "_Skriv den fulde livshistorie her._", "Min egen tekst.", StringComparison.Ordinal);

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.ErrorMessage.Should().BeNull();
            viewModel.Editor.MarkdownText.Should().Contain("Person: Ændret notat")
                .And.Contain("Min egen tekst.");
            viewModel.Editor.CreateDocument().Metadata!.SyncBaseline!.Approved.Person.Notes
                .Should().Equal("Ændret notat");
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldDefaultNewGedcomInformationToGedcom()
    {
        using var firstFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        using var secondFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "1 BIRT",
            "2 DATE 12 MAR 1900",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var settings = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var differenceDialog = new RecordingGedcomDifferenceDialogService();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new SequencedGedcomFilePickerService([firstFile.Path, secondFile.Path]),
            settingsService: settings,
            gedcomDifferenceDialogService: differenceDialog,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownFileStore: new FileSystemMarkdownFileStore());

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        differenceDialog.LastDifferences.Should().Contain(difference =>
            difference.Difference.FieldName == "Genereret sektion" &&
            difference.UseGedcomByDefault &&
            difference.CandidateContent!.Contains("12 MAR 1900", StringComparison.Ordinal));
        viewModel.ImportPhaseText.Should().Be("Afvist");
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldApplyApprovedCandidateAndPreserveFreeText()
    {
        using var firstFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        using var secondFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "1 BIRT",
            "2 DATE 12 MAR 1900",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var settings = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var differenceDialog = new ChoosingGedcomDifferenceDialogService(true);
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new SequencedGedcomFilePickerService([firstFile.Path, secondFile.Path]),
            settingsService: settings,
            gedcomDifferenceDialogService: differenceDialog,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownFileStore: new FileSystemMarkdownFileStore());

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.Editor!.MarkdownText = viewModel.Editor.MarkdownText
            .Replace("_Skriv den fulde livshistorie her._", "Min egen tekst.", StringComparison.Ordinal);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        viewModel.Editor.MarkdownText.Should().Contain("Min egen tekst.");
        viewModel.Editor.MarkdownText.Should().Contain("12 MAR 1900");
        viewModel.Editor.IsDirty.Should().BeTrue();
        differenceDialog.LastDifferences.Should().NotBeEmpty();
        differenceDialog.LastDifferences.Should().OnlyContain(item =>
            item.CandidateContent != null && item.UseGedcomByDefault);
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldApplyIndividualFieldChoicesToPreviewCandidate()
    {
        using var firstFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "1 BIRT",
            "2 DATE 1 JAN 1900",
            "2 PLAC Odense",
            "0 TRLR");
        using var secondFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "1 BIRT",
            "2 DATE 2 FEB 1901",
            "2 PLAC Aarhus",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var settings = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var dialog = new PathChoosingGedcomDifferenceDialogService("person.birthPlace");
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new SequencedGedcomFilePickerService([firstFile.Path, secondFile.Path]),
            settingsService: settings,
            gedcomDifferenceDialogService: dialog,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownFileStore: new FileSystemMarkdownFileStore());

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
            var visibleFact = "1 JAN 1900 i Odense";
            var factIndex = viewModel.Editor!.MarkdownText.IndexOf(visibleFact, StringComparison.Ordinal);
            viewModel.Editor.MarkdownText = viewModel.Editor.MarkdownText[..factIndex] +
                                            "3 MAR 1902 i Odense" +
                                            viewModel.Editor.MarkdownText[(factIndex + visibleFact.Length)..];
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            dialog.LastDifferences.Select(item => item.StructuredDifference!.Path)
                .Should().Contain(["person.birthDate", "person.birthPlace"]);
            dialog.LastDifferences.Should().Contain(item =>
                item.StructuredDifference!.Path.StartsWith("person.events[", StringComparison.Ordinal));
            viewModel.Editor!.MarkdownText.Should().Contain("3 MAR 1902 i Aarhus");
            viewModel.Editor.MarkdownText.Should().Contain("1 JAN 1900");
            viewModel.Editor.MarkdownText.Should().NotContain("2 FEB 1901");
            viewModel.Editor.IsDirty.Should().BeTrue();
            var candidate = viewModel.Editor.CreateDocument();
            candidate.Metadata!.SyncBaseline!.Imported.Person.BirthPlace.Should().Be("Aarhus");
            candidate.Metadata.SyncBaseline.Approved.Person.BirthDate.Should().Be("3 MAR 1902");
            candidate.Metadata.SyncBaseline.Approved.Person.BirthPlace.Should().Be("Aarhus");
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldNotApplyDefaultCandidate_WhenTemplateChangeIsRejected()
    {
        using var firstFile = CreateTemporaryGedcomFile(
            "0 HEAD", "1 CHAR UTF-8", "0 @I1@ INDI", "1 NAME Anna /Jensen/", "1 BIRT", "2 DATE 1 JAN 1900", "0 TRLR");
        using var secondFile = CreateTemporaryGedcomFile(
            "0 HEAD", "1 CHAR UTF-8", "0 @I1@ INDI", "1 NAME Anna /Jensen/", "1 BIRT", "2 DATE 2 FEB 1901", "0 TRLR");
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var appSettings = new AppSettings { DefaultMarkdownOutputFolder = folder };
        var settings = new RecordingApplicationSettingsService(appSettings);
        var dialog = new PathChoosingGedcomDifferenceDialogService("person.birthDate");
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new SequencedGedcomFilePickerService([firstFile.Path, secondFile.Path]),
            settingsService: settings, gedcomDifferenceDialogService: dialog,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownFileStore: new FileSystemMarkdownFileStore());
        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
            var original = viewModel.Editor!.MarkdownText;
            var path = viewModel.SelectedPerson!.MarkdownFilePath;
            var originalBytes = File.ReadAllBytes(path);
            var template = BiographyTemplateEditorModel.CreateDefault();
            var templatePath = Path.Combine(folder, "ny.slaegtskabelon");
            new TemplateEditorStorageService().Save(templatePath, new(template.Version, template.Blocks.Select(block =>
                block.Type == BiographyTemplateBlockType.Facts ? block with { Heading = "Mine fakta" } : block).ToArray()));
            appSettings.GlobalBiographyTemplatePath = templatePath;
            viewModel.GlobalBiographyTemplatePath = templatePath;

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            dialog.LastDifferences.Select(item => item.StructuredDifference!.Path)
                .Should().Contain(["person.birthDate", "template"]);
            viewModel.Editor!.MarkdownText.Should().Be(original);
            File.ReadAllBytes(path).Should().Equal(originalBytes);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldLeaveDocumentUnchanged_WhenCandidateIsRejected()
    {
        using var firstFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        using var secondFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "1 BIRT",
            "2 DATE 12 MAR 1900",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var settings = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var differenceDialog = new ChoosingGedcomDifferenceDialogService(false);
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new SequencedGedcomFilePickerService([firstFile.Path, secondFile.Path]),
            settingsService: settings,
            gedcomDifferenceDialogService: differenceDialog,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownFileStore: new FileSystemMarkdownFileStore());

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        var original = viewModel.Editor!.MarkdownText;
        var snapshotDirectory = Path.Combine(outputFolder, ".slaegtsassistent", "gedcom");
        var snapshotBefore = Directory.GetFiles(snapshotDirectory)
            .ToDictionary(path => Path.GetFileName(path)!, File.ReadAllBytes, StringComparer.Ordinal);
        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        viewModel.Editor.MarkdownText.Should().Be(original);
        viewModel.Editor.MarkdownText.Should().NotContain("12 MAR 1900");
        viewModel.Editor.IsDirty.Should().BeFalse();
        viewModel.ImportPhaseText.Should().Be("Afvist");
        var snapshotAfter = Directory.GetFiles(snapshotDirectory)
            .ToDictionary(path => Path.GetFileName(path)!, File.ReadAllBytes, StringComparer.Ordinal);
        snapshotAfter.Keys.Should().BeEquivalentTo(snapshotBefore.Keys);
        foreach (var file in snapshotBefore)
        {
            snapshotAfter[file.Key].Should().Equal(file.Value);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldLoadPeople_WhenSelectedFileHasNoExtension()
    {
        using var file = CreateTemporaryGedcomFileWithoutExtension(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var picker = new FakeGedcomFilePickerService(file.Path);
        var loader = new RecordingGedcomLoader(path => new GedcomLoader().Load(path));
        var exporter = new RecordingMarkdownBiographyExportService();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: picker,
            gedcomLoader: loader,
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownBiographyExportService: exporter);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        loader.Calls.Should().Be(1);
        viewModel.People.Should().HaveCount(1);
        viewModel.People[0].DisplayName.Should().Be("Anna Jensen");
        viewModel.SelectedGedcomFilePath.Should().Be(file.Path);
    }

    [Fact]
    public void EmptyWorkspace_ShouldNotAppearDuringImportOrError()
    {
        var viewModel = new MainWindowViewModel();
        viewModel.ShowEmptyWorkspace.Should().BeTrue();
        viewModel.ShowNoPersonSelected.Should().BeTrue();

        viewModel.IsImporting = true;
        viewModel.ShowEmptyWorkspace.Should().BeFalse();
        viewModel.ShowNoPersonSelected.Should().BeFalse();
        viewModel.IsImporting = false;
        viewModel.ErrorMessage = "Indlæsningen fejlede";
        viewModel.ShowEmptyWorkspace.Should().BeFalse();
        viewModel.ErrorMessage = null;
        viewModel.ShowEmptyWorkspace.Should().BeTrue();
    }

    [Fact]
    public async Task PersonFilterText_ShouldFilterPeopleByName()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I2@ INDI",
            "1 NAME Bo /Jensen/",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            gedcomLoader: new RecordingGedcomLoader(path => new GedcomLoader().Load(path)),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }));

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.PersonFilterText = "ingen træffere";
        viewModel.ShowNoSearchResults.Should().BeTrue();
        viewModel.ShowEmptyWorkspace.Should().BeFalse();
        viewModel.IsImporting = true;
        viewModel.ShowNoSearchResults.Should().BeFalse();
        viewModel.IsImporting = false;
        viewModel.ClearPersonFilterCommand.Execute(null);
        viewModel.ShowNoSearchResults.Should().BeFalse();
        viewModel.People.Should().HaveCount(2);
        viewModel.PersonFilterText = "anna";

        viewModel.People.Should().HaveCount(1);
        viewModel.People[0].DisplayName.Should().Be("Anna Jensen");
    }

    [Fact]
    public async Task PersonFilterText_ShouldKeepPreviewHtmlAndRawGedcom_ForFilteredPerson()
    {
        using var file = CreateTwoPersonGedcomFile();
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateRealStorageViewModel(file.Path, outputFolder);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.PersonFilterText = "anna";

        viewModel.SelectedPerson.Should().NotBeNull();
        viewModel.SelectedPerson!.DisplayName.Should().Be("Anna Jensen");
        viewModel.SelectedPerson.RawGedcom.Should().Contain("Anna /Jensen/");
        viewModel.Editor.Should().NotBeNull();
        viewModel.Editor!.MarkdownText.Should().NotBeNullOrWhiteSpace();
        viewModel.Editor.PreviewHtml.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public Task GedcomkontrolÅbnerDenValgtePersonIEditorenFraBeggeFaner() => HeadlessTestApplication.RunAsync(async () =>
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD", "1 SOUR Prøve", "1 GEDC", "2 VERS 5.5.1", "1 CHAR UTF-8",
            "0 @I1@ INDI", "1 NAME Anna /Jensen/", "1 BIRT", "2 DATE 20 FEB 1900", "1 DEAT", "2 DATE 10 FEB 1890",
            "0 @I2@ INDI", "1 NAME Bo /Jensen/", "1 EVEN", "2 TYPE Konfirmation",
            "0 @F1@ FAM", "0 TRLR");
        var folder = Directory.CreateTempSubdirectory("gedcom-person-");
        var owner = new Window();
        var service = new AvaloniaGedcomValidationService(new ClassicDesktopStyleApplicationLifetime { MainWindow = owner });
        var model = CreateRealStorageViewModel(file.Path, folder.FullName, service);
        owner.Show();

        try
        {
            await model.SelectGedcomFileCommand.ExecuteAsync(null);
            model.SelectedGedcomFilePath.Should().Be(file.Path);
            var annaEditor = model.Editor!;
            annaEditor.MarkdownText += "\nAnnas ugemte tekst.";
            model.PersonFilterText = "Bo";
            model.ShowGedcomValidationCommand.Execute(null);

            var window = service.CurrentWindow;
            window.Should().NotBeNull();
            var workspace = (WorkspaceViewModel)window!.DataContext!;
            await workspace.LoadAsync(file.Path);
            Dispatcher.UIThread.RunJobs();
            var validation = window.GetVisualDescendants().OfType<ValidationView>().Single();
            var openFindingPerson = validation.FindControl<Button>("OpenFindingPerson")!;

            workspace.SelectedFindingEntry = workspace.FindingEntries.Single(entry => entry.Row.Rule == "SEM-009");
            openFindingPerson.IsVisible.Should().BeFalse();
            workspace.SelectedFindingEntry = workspace.FindingEntries.Single(entry => entry.Row.Rule == "SEM-004");
            openFindingPerson.IsVisible.Should().BeTrue();
            openFindingPerson.Command!.Execute(null);
            model.SelectedPerson!.RecordId.Should().Be("@I1@");
            model.Editor.Should().BeSameAs(annaEditor);
            model.Editor!.MarkdownText.Should().EndWith("Annas ugemte tekst.");
            model.DocumentTabIndex.Should().Be(1);

            window.IsVisible.Should().BeTrue();
            window.WindowState.Should().Be(WindowState.Normal);
            window.Activate();
            window.DataContext.Should().BeSameAs(workspace);
            validation.FindControl<ListBox>("FindingList")!.SelectedItem.Should().Be(workspace.SelectedFindingEntry);
            workspace.SelectAdviceCommand.Execute(null);
            workspace.ShowAllAdviceCommand.Execute(null);
            workspace.SelectedAdvice = workspace.Advice.Single(row => row.Rule == "RÅD-007");
            workspace.SelectedRecord = workspace.AffectedRecords.Single(row => row.Xref == "@I2@");
            Dispatcher.UIThread.RunJobs();
            var advisor = window.GetVisualDescendants().OfType<AdvisorView>().Single();
            var openAdvicePerson = advisor.FindControl<Button>("OpenAdvicePerson")!;
            openAdvicePerson.IsVisible.Should().BeTrue();
            openAdvicePerson.Command!.Execute(null);
            model.SelectedPerson!.RecordId.Should().Be("@I2@");
            model.DocumentTabIndex.Should().Be(1);
            model.HasDirtyEditors.Should().BeTrue();

            window.IsVisible.Should().BeTrue();
            window.WindowState.Should().Be(WindowState.Normal);
            window.Activate();
            var otherPath = Path.Combine(folder.FullName, "anden.ged");
            File.Copy(file.Path, otherPath);
            workspace.ActiveTab = 0;
            await workspace.LoadAsync(otherPath);
            workspace.SelectedFindingEntry = workspace.FindingEntries.Single(entry => entry.Row.Rule == "SEM-004");
            workspace.OpenPersonEditorCommand.Execute(null);
            workspace.PersonEditorMessage.Should().Contain("aktive GEDCOM-fil");
            model.SelectedPerson.RecordId.Should().Be("@I2@");

            var duplicate = (await File.ReadAllTextAsync(file.Path)).Replace("0 TRLR",
                "0 @I1@ INDI\n1 NAME En anden /Jensen/\n0 TRLR", StringComparison.Ordinal);
            await File.WriteAllTextAsync(otherPath, duplicate);
            await workspace.LoadAsync(otherPath);
            workspace.SelectedFindingEntry = workspace.FindingEntries.Single(entry => entry.Row.Rule == "SYN-003");
            workspace.OpenPersonEditorCommand.Execute(null);
            workspace.PersonEditorMessage.Should().Contain("forekommer flere gange");
            model.SelectedPerson.RecordId.Should().Be("@I2@");
        }
        finally
        {
            owner.Close();
            folder.Delete(recursive: true);
        }
    });

    [Fact]
    public async Task PersonFilterText_ShouldShowRawGedcom_AfterRestartFromSnapshot()
    {
        using var file = CreateTwoPersonGedcomFile();
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        await CreateRealStorageViewModel(file.Path, outputFolder)
            .SelectGedcomFileCommand.ExecuteAsync(null);

        var restarted = CreateRealStorageViewModel(file.Path, outputFolder);
        restarted.PersonFilterText = "anna";

        restarted.SelectedPerson.Should().NotBeNull();
        restarted.SelectedPerson!.RawGedcom.Should().Contain("Anna /Jensen/");
        restarted.Editor!.PreviewHtml.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task PersonFilterText_ShouldNotMarkEditorsDirty_WhenFilterIsChangedOrCleared()
    {
        using var file = CreateTwoPersonGedcomFile();
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateRealStorageViewModel(file.Path, outputFolder);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.PersonFilterText = "anna";
        viewModel.PersonFilterText = string.Empty;
        viewModel.PersonFilterText = "bo";

        viewModel.HasDirtyEditors.Should().BeFalse();
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldNotMarkOpenEditorsDirty_WhenReimportingUnchangedGedcom()
    {
        using var file = CreateTwoPersonGedcomFile();
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateRealStorageViewModel(file.Path, outputFolder);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        foreach (var person in viewModel.People.ToList())
        {
            viewModel.SelectedPerson = person;
        }

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.PersonFilterText = "anna";
        viewModel.PersonFilterText = string.Empty;

        viewModel.HasDirtyEditors.Should().BeFalse();
    }

    [Fact]
    public async Task PersonFilterText_ShouldNotMarkEditorsDirty_WhenSwitchingPerson()
    {
        using var file = CreateTwoPersonGedcomFile();
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateRealStorageViewModel(file.Path, outputFolder);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        foreach (var person in viewModel.People.ToList())
        {
            viewModel.SelectedPerson = person;
        }

        viewModel.HasDirtyEditors.Should().BeFalse();
    }

    [Fact]
    public async Task PersonFilterText_ShouldFilterCaseInsensitive()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            gedcomLoader: new RecordingGedcomLoader(path => new GedcomLoader().Load(path)),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }));

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.PersonFilterText = "ANNA";

        viewModel.People.Should().HaveCount(1);
        viewModel.People[0].DisplayName.Should().Be("Anna Jensen");
    }

    [Fact]
    public async Task PersonFilterText_ShouldShowAllPeople_WhenFilterIsEmpty()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I2@ INDI",
            "1 NAME Bo /Jensen/",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            gedcomLoader: new RecordingGedcomLoader(path => new GedcomLoader().Load(path)),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }));

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.PersonFilterText = "anna";
        viewModel.PersonFilterText = string.Empty;

        viewModel.People.Select(person => person.DisplayName)
            .Should()
            .ContainInOrder("Anna Jensen", "Bo Jensen");
    }

    [Fact]
    public async Task PersonFilterText_ShouldFilterPeopleByRecordId()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I2@ INDI",
            "1 NAME Bo /Jensen/",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            gedcomLoader: new RecordingGedcomLoader(path => new GedcomLoader().Load(path)),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }));

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.PersonFilterText = "i2";

        viewModel.People.Should().HaveCount(1);
        viewModel.People[0].RecordId.Should().Be("@I2@");
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldLoadSelectedPersonsMarkdown_IntoEditor()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var picker = new FakeGedcomFilePickerService(file.Path);
        var loader = new RecordingGedcomLoader(path => new GedcomLoader().Load(path));
        var markdownFileStore = new RecordingMarkdownFileStore(_ => "# Redigeret biografi");
        var viewModel = CreateViewModel(
            gedcomFilePickerService: picker,
            gedcomLoader: loader,
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownFileStore: markdownFileStore);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        viewModel.Editor.Should().NotBeNull();
        viewModel.Editor!.MarkdownText.Should().Be("# Redigeret biografi");
        viewModel.Editor.PreviewMode.Should().Be(PreviewMode.Web);
        markdownFileStore.LastReadPath.Should().NotBeNull();
        markdownFileStore.LastReadPath.Should().EndWith(".md");
    }

    [Fact]
    public async Task SaveAllCommand_ShouldSaveAllDirtyEditors()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I2@ INDI",
            "1 NAME Bo /Jensen/",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var markdownFileStore = new RecordingMarkdownFileStore(_ => "# Original tekst");
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            gedcomLoader: new RecordingGedcomLoader(path => new GedcomLoader().Load(path)),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownFileStore: markdownFileStore);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        var anna = viewModel.People.Single(person => person.DisplayName == "Anna Jensen");
        var bo = viewModel.People.Single(person => person.DisplayName == "Bo Jensen");

        viewModel.SelectedPerson = anna;
        viewModel.Editor!.MarkdownText = "# Anna ændret";
        viewModel.SelectedPerson = bo;
        viewModel.Editor!.MarkdownText = "# Bo ændret";

        viewModel.HasDirtyEditors.Should().BeTrue();
        viewModel.SaveAllCommand.CanExecute(null).Should().BeTrue();

        viewModel.SaveAllCommand.Execute(null);

        markdownFileStore.Writes.Should().Contain(write =>
            write.Path == anna.MarkdownFilePath && write.Content == "# Anna ændret");
        markdownFileStore.Writes.Should().Contain(write =>
            write.Path == bo.MarkdownFilePath && write.Content == "# Bo ændret");
        viewModel.HasDirtyEditors.Should().BeFalse();
        viewModel.SaveAllCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task SaveAllCommand_WhenStorageFails_ShouldKeepChangesAndExposeDanishError()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownFileStore: new FailingMarkdownFileStore());

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.Editor!.MarkdownText = "# Brugerens ændring";

        var action = () => viewModel.SaveAllCommand.Execute(null);

        action.Should().NotThrow();
        viewModel.Editor.IsDirty.Should().BeTrue();
        viewModel.Editor.MarkdownText.Should().Be("# Brugerens ændring");
        viewModel.HasDirtyEditors.Should().BeTrue();
        viewModel.ErrorMessage.Should().Contain("Kunne ikke gemme Markdown-fil");
        viewModel.ErrorMessage.Should().Contain("Simuleret skrivefejl");
    }

    [Fact]
    public async Task ConfirmCloseAsync_ShouldAllowClose_WithoutPrompt_WhenNothingIsDirty()
    {
        var unsavedChangesDialogService = new RecordingUnsavedChangesDialogService(UnsavedChangesDecision.Annullér);
        var viewModel = CreateViewModel(unsavedChangesDialogService: unsavedChangesDialogService);

        var canClose = await viewModel.ConfirmCloseAsync();

        canClose.Should().BeTrue();
        unsavedChangesDialogService.Calls.Should().Be(0);
    }

    [Fact]
    public async Task ConfirmCloseAsync_ShouldSaveAndAllowClose_WhenUserChoosesGem()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var markdownFileStore = new RecordingMarkdownFileStore(_ => "# Original tekst");
        var unsavedChangesDialogService = new RecordingUnsavedChangesDialogService(UnsavedChangesDecision.Gem);
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            gedcomLoader: new RecordingGedcomLoader(path => new GedcomLoader().Load(path)),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownFileStore: markdownFileStore,
            unsavedChangesDialogService: unsavedChangesDialogService);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.Editor!.MarkdownText = "# Ændret";

        var canClose = await viewModel.ConfirmCloseAsync();

        canClose.Should().BeTrue();
        unsavedChangesDialogService.Calls.Should().Be(1);
        markdownFileStore.LastWriteContent.Should().Be("# Ændret");
        viewModel.HasDirtyEditors.Should().BeFalse();
    }

    [Fact]
    public async Task ConfirmCloseAsync_WhenSavingFails_ShouldCancelCloseAndKeepChanges()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownFileStore: new FailingMarkdownFileStore(),
            unsavedChangesDialogService: new RecordingUnsavedChangesDialogService(
                UnsavedChangesDecision.Gem));

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.Editor!.MarkdownText = "# Brugerens ændring";

        var canClose = await viewModel.ConfirmCloseAsync();

        canClose.Should().BeFalse();
        viewModel.HasDirtyEditors.Should().BeTrue();
        viewModel.ErrorMessage.Should().Contain("Simuleret skrivefejl");
    }

    [Fact]
    public async Task ConfirmCloseAsync_ShouldAllowClose_WhenUserChoosesKassér()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var markdownFileStore = new RecordingMarkdownFileStore(_ => "# Original tekst");
        var unsavedChangesDialogService = new RecordingUnsavedChangesDialogService(UnsavedChangesDecision.Kassér);
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            gedcomLoader: new RecordingGedcomLoader(path => new GedcomLoader().Load(path)),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownFileStore: markdownFileStore,
            unsavedChangesDialogService: unsavedChangesDialogService);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.Editor!.MarkdownText = "# Ændret";

        var canClose = await viewModel.ConfirmCloseAsync();

        canClose.Should().BeTrue();
        unsavedChangesDialogService.Calls.Should().Be(1);
        markdownFileStore.LastWriteContent.Should().BeNull();
        viewModel.HasDirtyEditors.Should().BeTrue();
    }

    [Fact]
    public async Task ConfirmCloseAsync_ShouldCancelClose_WhenUserChoosesAnnuller()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var markdownFileStore = new RecordingMarkdownFileStore(_ => "# Original tekst");
        var unsavedChangesDialogService = new RecordingUnsavedChangesDialogService(UnsavedChangesDecision.Annullér);
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            gedcomLoader: new RecordingGedcomLoader(path => new GedcomLoader().Load(path)),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownFileStore: markdownFileStore,
            unsavedChangesDialogService: unsavedChangesDialogService);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.Editor!.MarkdownText = "# Ændret";

        var canClose = await viewModel.ConfirmCloseAsync();

        canClose.Should().BeFalse();
        unsavedChangesDialogService.Calls.Should().Be(1);
        markdownFileStore.LastWriteContent.Should().BeNull();
        viewModel.HasDirtyEditors.Should().BeTrue();
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldAskForOutputFolderAndThenLoad_WhenOutputIsMissing()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var selectedOutputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var picker = new FakeGedcomFilePickerService(file.Path);
        var folderPicker = new RecordingFolderPickerService(selectedOutputFolder);
        var loader = new RecordingGedcomLoader(path => new GedcomLoader().Load(path));
        var settingsService = new RecordingApplicationSettingsService(new AppSettings());
        var exporter = new RecordingMarkdownBiographyExportService();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: picker,
            folderPickerService: folderPicker,
            gedcomLoader: loader,
            settingsService: settingsService,
            markdownBiographyExportService: exporter);

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        loader.Calls.Should().Be(1);
        viewModel.StandardMarkdownOutputFolder.Should().Be(selectedOutputFolder);
        folderPicker.Calls.Should().Be(1);
        exporter.LastOutputFolder.Should().Be(selectedOutputFolder);
        settingsService.SavedSettings.Should().NotBeNull();
        settingsService.SavedSettings!.DefaultMarkdownOutputFolder.Should().Be(selectedOutputFolder);
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldReplacePeople_WhenLoadingAgain()
    {
        using var firstFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        using var secondFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I2@ INDI",
            "1 NAME Bo /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var picker = new SequencedGedcomFilePickerService([firstFile.Path, secondFile.Path]);
        var loader = new RecordingGedcomLoader(path => new GedcomLoader().Load(path));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: picker,
            gedcomLoader: loader,
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }));

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        loader.Calls.Should().Be(2);
        viewModel.People.Should().HaveCount(1);
        viewModel.People[0].DisplayName.Should().Be("Bo Jensen");
        viewModel.SelectedGedcomFilePath.Should().Be(secondFile.Path);
    }

    [Fact]
    public async Task SelectGedcomFileCommand_WhenKnownPersonChangesName_ShouldReuseExistingDocument()
    {
        using var firstFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        using var secondFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Andersen/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var settingsService = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new SequencedGedcomFilePickerService([firstFile.Path, secondFile.Path]),
            settingsService: settingsService,
            markdownBiographyExportService: new MarkdownBiographyExportService(settingsService),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
            gedcomSnapshotStore: new FileSystemGedcomSnapshotStore(),
            gedcomDifferenceDialogService: new ChoosingGedcomDifferenceDialogService(true));

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
            viewModel.People.Should().ContainSingle();
            var originalPath = viewModel.People[0].MarkdownFilePath;
            viewModel.Editor!.MarkdownText += "\nBrugerens frie tekst.\n";
            viewModel.SaveAllCommand.Execute(null);

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            Directory.GetFiles(outputFolder, "*.md").Should().ContainSingle().Which.Should().Be(originalPath);
            viewModel.People.Should().ContainSingle();
            viewModel.People[0].RecordId.Should().Be("@I1@");
            viewModel.People[0].DisplayName.Should().Be("Anna Andersen");
            viewModel.People[0].MarkdownFilePath.Should().Be(originalPath);
            viewModel.Editor.Should().NotBeNull();
            viewModel.Editor!.MarkdownText.Should().Contain("Brugerens frie tekst.");
        }
        finally
        {
            if (Directory.Exists(outputFolder))
            {
                Directory.Delete(outputFolder, recursive: true);
            }
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_WhenRecordIdHasDuplicateDocuments_ShouldMarkAmbiguousAndOpenNeither()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var metadata = new BiographyDocumentMetadata(
            1,
            "@I1@",
            "Anna Jensen",
            new BiographyFactsSnapshot("Anna Jensen", null, null, null, null, null, []));
        File.WriteAllText(
            Path.Combine(outputFolder, "anna-a.md"),
            BiographyDocumentSerializer.Serialize(metadata, "# Første dokument\n"));
        File.WriteAllText(
            Path.Combine(outputFolder, "anna-b.md"),
            BiographyDocumentSerializer.Serialize(metadata, "# Andet dokument\n"));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog());

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.People.Should().ContainSingle();
            viewModel.People[0].SyncStatus.Should().Be(BiographySyncStatus.Tvetydig);
            viewModel.People[0].SyncStatusText.Should().Be("Tvetydig");
            viewModel.Editor.Should().BeNull();
            viewModel.ErrorMessage.Should().Contain("flere Markdown-dokumenter");
            Directory.GetFiles(outputFolder, "*.md").Should().HaveCount(2);
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_AfterSecondImport_ShouldKeepDocumentsMissingFromLatestGedcomVisible()
    {
        using var firstFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        using var secondFile = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I2@ INDI",
            "1 NAME Bo /Jensen/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var settingsService = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new SequencedGedcomFilePickerService([firstFile.Path, secondFile.Path]),
            settingsService: settingsService,
            markdownBiographyExportService: new MarkdownBiographyExportService(settingsService),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog());

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.People.Select(person => person.RecordId)
                .Should().BeEquivalentTo("@I1@", "@I2@");
            Directory.GetFiles(outputFolder, "*.md").Should().HaveCount(2);
        }
        finally
        {
            if (Directory.Exists(outputFolder))
            {
                Directory.Delete(outputFolder, recursive: true);
            }
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_WhenExpectedFileHasUnknownVersion_ShouldPreserveAndBlockIt()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var tree = new GedcomLoader().Load(file.Path);
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var documentPath = Path.Combine(
            outputFolder,
            BiographyFileNameGenerator.Generate(tree.FindPerson("@I1@")!));
        const string content = "---\nformatVersion: 99\nrecordId: \"@I1@\"\n---\n# Bevar mig\n";
        File.WriteAllText(documentPath, content);
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
            markdownFileStore: new FileSystemMarkdownFileStore());

        try
        {
            var action = () => viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            await action.Should().NotThrowAsync();
            File.ReadAllText(documentPath).Should().Be(content);
            Directory.GetFiles(outputFolder, "*.md").Should().ContainSingle();
            viewModel.People.Should().ContainSingle();
            viewModel.People[0].HasDocumentDiagnostic.Should().BeTrue();
            viewModel.People[0].DocumentErrorCategory.Should().Be("Ikke-understøttet formatversion");
            viewModel.Editor.Should().BeNull();
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_WhenOlderFormatMigrationIsApproved_ShouldUpgradeAndPreserveFreeText()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var tree = new GedcomLoader().Load(file.Path);
        var person = tree.FindPerson("@I1@")!;
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var documentPath = Path.Combine(outputFolder, BiographyFileNameGenerator.Generate(person));
        var oldMetadata = new BiographyDocumentMetadata(
            1,
            person.RecordId,
            person.FullName,
            BiographyFactsSnapshot.FromPerson(person));
        File.WriteAllText(
            documentPath,
            BiographyDocumentSerializer.Serialize(
                oldMetadata,
                "# Anna Jensen\n\n## Biografi\nBrugerens frie tekst.\n"));
        var differenceDialog = new ChoosingGedcomDifferenceDialogService(useGedcom: true);
        var settingsService = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: settingsService,
            markdownBiographyExportService: new MarkdownBiographyExportService(settingsService),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            gedcomDifferenceDialogService: differenceDialog);

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            differenceDialog.LastDifferences.Should().ContainSingle();
            differenceDialog.LastDifferences[0].RequiresMigration.Should().BeTrue();
            differenceDialog.LastDifferences[0].BaselineStatus.Should().Be(BiographyBaselineStatus.Missing);
            viewModel.HasDirtyEditors.Should().BeFalse();
            var migrated = BiographyDocumentParser.Parse(File.ReadAllText(documentPath));
            migrated.Metadata!.FormatVersion.Should().Be(BiographyDocumentParser.CurrentFormatVersion);
            migrated.Body.Should().Contain("Brugerens frie tekst.");
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_WhenApprovedChangeHitsCleanOpenEditor_ShouldWriteToDiskAndStayClean()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var tree = new GedcomLoader().Load(file.Path);
        var person = tree.FindPerson("@I1@")!;
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var documentPath = Path.Combine(outputFolder, BiographyFileNameGenerator.Generate(person));
        File.WriteAllText(
            documentPath,
            BiographyDocumentSerializer.Serialize(
                new BiographyDocumentMetadata(
                    1,
                    person.RecordId,
                    person.FullName,
                    BiographyFactsSnapshot.FromPerson(person)),
                "# Anna Jensen\n\n## Biografi\nBrugerens frie tekst.\n"));
        var settingsService = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: settingsService,
            markdownBiographyExportService: new MarkdownBiographyExportService(settingsService),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            gedcomDifferenceDialogService: new ChoosingGedcomDifferenceDialogService(useGedcom: true));

        try
        {
            viewModel.Editor.Should().NotBeNull();
            viewModel.Editor!.IsDirty.Should().BeFalse();

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.HasDirtyEditors.Should().BeFalse();
            viewModel.Editor!.IsDirty.Should().BeFalse();
            viewModel.SaveStatusText.Should().Be("Gemt");
            var onDisk = BiographyDocumentParser.Parse(File.ReadAllText(documentPath));
            onDisk.Metadata!.FormatVersion.Should().Be(BiographyDocumentParser.CurrentFormatVersion);
            onDisk.Body.Should().Contain("Brugerens frie tekst.");
            viewModel.Editor.CreateDocument().Metadata!.FormatVersion
                .Should().Be(BiographyDocumentParser.CurrentFormatVersion);
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_WhenApprovedChangeHitsEditedOpenEditor_ShouldKeepItUnsavedAndNotWriteToDisk()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var tree = new GedcomLoader().Load(file.Path);
        var person = tree.FindPerson("@I1@")!;
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var documentPath = Path.Combine(outputFolder, BiographyFileNameGenerator.Generate(person));
        var originalContent = BiographyDocumentSerializer.Serialize(
            new BiographyDocumentMetadata(
                1,
                person.RecordId,
                person.FullName,
                BiographyFactsSnapshot.FromPerson(person)),
            "# Anna Jensen\n\n## Biografi\nBrugerens frie tekst.\n");
        File.WriteAllText(documentPath, originalContent);
        var settingsService = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: settingsService,
            markdownBiographyExportService: new MarkdownBiographyExportService(settingsService),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            gedcomDifferenceDialogService: new ChoosingGedcomDifferenceDialogService(useGedcom: true));

        try
        {
            viewModel.Editor!.MarkdownText = "# Anna Jensen\n\n## Biografi\nBrugerens frie tekst.\nNy linje.\n";

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.HasDirtyEditors.Should().BeTrue();
            File.ReadAllText(documentPath).Should().Be(originalContent);
            viewModel.Editor!.MarkdownText.Should().Contain("Ny linje.");
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldRequireReviewForUnknownBaselineVersion()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var tree = new GedcomLoader().Load(file.Path);
        var person = tree.FindPerson("@I1@")!;
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var settings = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var generator = new BiographyTemplateMarkdownGenerator();
        var generated = BiographyDocumentParser.Parse(generator.Generate(person));
        var unknownBaseline = generated.Metadata!.SyncBaseline! with { Version = 99 };
        var content = BiographyDocumentSerializer.Serialize(
            generated.Metadata with { SyncBaseline = unknownBaseline },
            generated.Body);
        var path = Path.Combine(outputFolder, BiographyFileNameGenerator.Generate(person));
        File.WriteAllText(path, content);
        var dialog = new RecordingGedcomDifferenceDialogService();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: settings,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            gedcomDifferenceDialogService: dialog);

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            dialog.LastDifferences.Should().ContainSingle();
            dialog.LastDifferences[0].BaselineStatus.Should().Be(BiographyBaselineStatus.UnsupportedVersion);
            dialog.LastDifferences[0].RequiresMigration.Should().BeTrue();
            File.ReadAllText(path).Should().Be(content);
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldSetErrorMessage_WhenLoaderFails()
    {
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var picker = new FakeGedcomFilePickerService("/tmp/invalid.ged");
        var loader = new ThrowingGedcomLoader(new GedcomLoadException("Filen kunne ikke laeses."));
        var viewModel = CreateViewModel(
            gedcomFilePickerService: picker,
            gedcomLoader: loader,
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }));

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

        viewModel.ErrorMessage.Should().Be("Kunne ikke indlæse GEDCOM-fil: Filen kunne ikke laeses.");
        viewModel.People.Should().BeEmpty();
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldRejectInvalidGlobalTemplateBeforeCommit()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var templatePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.md");
        File.WriteAllText(templatePath, "# Person\n{{ person.ukendt }}\n");
        var settings = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
            GlobalBiographyTemplatePath = templatePath,
        });
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: settings,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownFileStore: new FileSystemMarkdownFileStore());

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.ImportPhaseText.Should().Be("Fejl");
            viewModel.ErrorMessage.Should().Contain("tidligere skabelonformat");
            viewModel.ErrorMessage.Should().Contain(templatePath);
            viewModel.ErrorMessage.Should().Contain("standardskabelonen");
            Directory.Exists(outputFolder).Should().BeFalse();
        }
        finally
        {
            File.Delete(templatePath);
            if (Directory.Exists(outputFolder))
            {
                Directory.Delete(outputFolder, recursive: true);
            }
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldResolveMediaFromGedcomFolderAndPublishMissingMediaWarning()
    {
        var area = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var gedcomFolder = Directory.CreateDirectory(Path.Combine(area, "gedcom")).FullName;
        var outputFolder = Path.Combine(area, "markdown");
        var mediaFolder = Directory.CreateDirectory(Path.Combine(gedcomFolder, "medier")).FullName;
        File.WriteAllText(Path.Combine(mediaFolder, "anna foto.jpg"), "foto");
        var gedcomPath = Path.Combine(gedcomFolder, "familie.ged");
        File.WriteAllLines(gedcomPath,
        [
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "1 OBJE",
            "2 FILE medier/anna foto.jpg",
            "1 OBJE",
            "2 FILE medier/mangler.jpg",
            "0 TRLR",
        ]);
        var settings = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(gedcomPath),
            settingsService: settings,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownFileStore: new FileSystemMarkdownFileStore());

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.ImportPhaseText.Should().Be("Færdig");
            viewModel.ImportDiagnostics.Should().Contain(item =>
                item.Severity == GedcomDiagnosticSeverity.Warning &&
                item.Message.Contains("mangler.jpg", StringComparison.Ordinal));
            var markdown = File.ReadAllText(viewModel.People.Single().MarkdownFilePath);
            var body = BiographyDocumentParser.Parse(markdown).Body;
            body.Should().Contain("medier/anna foto.jpg").And.Contain("medier/mangler.jpg").And.NotContain("![");
        }
        finally
        {
            Directory.Delete(area, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_WhileReviewWaits_ShouldNotWriteAndCanBeCancelled()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var outputFolder = CreateBiographyWorkspace("@I1@", "Gammelt navn", "anna.md");
        var originalFiles = SnapshotFiles(outputFolder);
        var snapshotStore = new RecordingGedcomSnapshotStore();
        var dialog = new BlockingGedcomDifferenceDialogService();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownBiographyExportService: new MarkdownBiographyExportService(
                new RecordingApplicationSettingsService(new AppSettings())),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
            gedcomDifferenceDialogService: dialog,
            gedcomSnapshotStore: snapshotStore);
        var originalPeople = viewModel.People.Select(person => person.RecordId).ToArray();

        try
        {
            var importTask = viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
            await dialog.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

            viewModel.IsImporting.Should().BeTrue();
            viewModel.ImportPhaseText.Should().Be("Gennemgang");
            viewModel.SelectGedcomFileCommand.CanExecute(null).Should().BeFalse();
            viewModel.CancelImportCommand.CanExecute(null).Should().BeTrue();
            snapshotStore.SaveCalls.Should().Be(0);
            SnapshotFiles(outputFolder).Should().BeEquivalentTo(originalFiles);

            viewModel.CancelImportCommand.Execute(null);
            await importTask;

            viewModel.IsImporting.Should().BeFalse();
            viewModel.ImportPhaseText.Should().Be("Annulleret");
            viewModel.ErrorMessage.Should().Contain("annulleret");
            snapshotStore.SaveCalls.Should().Be(0);
            SnapshotFiles(outputFolder).Should().BeEquivalentTo(originalFiles);
            viewModel.People.Select(person => person.RecordId).Should().Equal(originalPeople);
        }
        finally
        {
            dialog.Complete(null);
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_WhenStartedInParallel_ShouldRunLoaderOnlyOnce()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var loader = new BlockingGedcomLoader(file.Path);
        var viewModel = CreateViewModel(
            gedcomLoader: loader,
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }));

        try
        {
            var firstImport = viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
            await loader.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

            var secondImport = viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
            await secondImport;

            loader.Calls.Should().Be(1);
            viewModel.IsImporting.Should().BeTrue();

            loader.Release();
            await firstImport;
        }
        finally
        {
            loader.Release();
            if (Directory.Exists(outputFolder))
            {
                Directory.Delete(outputFolder, recursive: true);
            }
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_WhenCommitFails_ShouldRollbackFilesAndKeepPublishedState()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I2@ INDI",
            "1 NAME Bo /Jensen/",
            "0 TRLR");
        var outputFolder = CreateBiographyWorkspace("@I1@", "Anna Jensen", "anna.md");
        var originalFiles = SnapshotFiles(outputFolder);
        var snapshotStore = new RecordingGedcomSnapshotStore();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownBiographyExportService: new PartiallyFailingMarkdownBiographyExportService(),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
            gedcomSnapshotStore: snapshotStore);
        var originalPeople = viewModel.People.Select(person => person.RecordId).ToArray();
        var originalSelectedGedcom = viewModel.SelectedGedcomFilePath;

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.ImportPhaseText.Should().Be("Fejl");
            viewModel.ErrorMessage.Should().Contain("rullet tilbage");
            snapshotStore.SaveCalls.Should().Be(0);
            SnapshotFiles(outputFolder).Should().BeEquivalentTo(originalFiles);
            viewModel.People.Select(person => person.RecordId).Should().Equal(originalPeople);
            viewModel.SelectedGedcomFilePath.Should().Be(originalSelectedGedcom);
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_WhenTemplatePreflightFails_ShouldNotCommitAnything()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var outputFolder = CreateBiographyWorkspace("@I2@", "Bo Jensen", "bo.md");
        var originalFiles = SnapshotFiles(outputFolder);
        var snapshotStore = new RecordingGedcomSnapshotStore();
        var exporter = new InvalidCandidateMarkdownBiographyExportService();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownBiographyExportService: exporter,
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
            gedcomSnapshotStore: snapshotStore);
        var originalPeople = viewModel.People.Select(person => person.RecordId).ToArray();

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.ImportPhaseText.Should().Be("Fejl");
            viewModel.HasImportStatus.Should().BeTrue();
            viewModel.ErrorMessage.Should().Contain("Forhåndskontrollen");
            snapshotStore.SaveCalls.Should().Be(0);
            exporter.WriteCalls.Should().Be(0);
            SnapshotFiles(outputFolder).Should().BeEquivalentTo(originalFiles);
            viewModel.People.Select(person => person.RecordId).Should().Equal(originalPeople);
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_WhenSnapshotCommitFails_ShouldRollbackNewDocuments()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            markdownBiographyExportService: new MarkdownBiographyExportService(
                new RecordingApplicationSettingsService(new AppSettings())),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog(),
            gedcomSnapshotStore: new FailingSaveGedcomSnapshotStore());

        try
        {
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.ImportPhaseText.Should().Be("Fejl");
            viewModel.ErrorMessage.Should().Contain("rullet tilbage");
            Directory.GetFiles(outputFolder, "*.md").Should().BeEmpty();
            SnapshotFiles(outputFolder).Should().BeEmpty();
            Directory.Exists(Path.Combine(outputFolder, ".slaegtsassistent")).Should().BeFalse();
            viewModel.People.Should().BeEmpty();
            viewModel.SelectedGedcomFilePath.Should().BeNull();
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task OpenSettingsCommand_ShouldPersistUpdatedFolders()
    {
        var settingsDialog = new RecordingSettingsDialogService(new AppSettings
        {
            DefaultGedcomInputFolder = "/tmp/ged-input",
            ShowDocumentMediaThumbnails = false,
            DefaultMarkdownOutputFolder = "/tmp/markdown-output",
        });
        var settingsService = new RecordingApplicationSettingsService(new AppSettings());
        var viewModel = CreateViewModel(settingsDialogService: settingsDialog, settingsService: settingsService);

        await viewModel.OpenSettingsCommand.ExecuteAsync(null);

        settingsDialog.Calls.Should().Be(1);
        viewModel.StandardGedcomInputFolder.Should().Be("/tmp/ged-input");
        viewModel.StandardMarkdownOutputFolder.Should().Be("/tmp/markdown-output");
        settingsService.SavedSettings.Should().NotBeNull();
        settingsService.SavedSettings!.DefaultGedcomInputFolder.Should().Be("/tmp/ged-input");
        settingsService.SavedSettings!.DefaultMarkdownOutputFolder.Should().Be("/tmp/markdown-output");
        settingsService.SavedSettings.ShowDocumentMediaThumbnails.Should().BeFalse();
        viewModel.ShowDocumentMediaThumbnails.Should().BeFalse();
    }

    [Fact]
    public async Task OpenSettingsCommand_ShouldKeepValues_WhenDialogIsCancelled()
    {
        var settingsService = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultGedcomInputFolder = "/tmp/old-input",
            DefaultMarkdownOutputFolder = "/tmp/old-output",
        });
        var settingsDialog = new RecordingSettingsDialogService(null);
        var viewModel = CreateViewModel(settingsDialogService: settingsDialog, settingsService: settingsService);

        await viewModel.OpenSettingsCommand.ExecuteAsync(null);

        viewModel.StandardGedcomInputFolder.Should().Be("/tmp/old-input");
        viewModel.StandardMarkdownOutputFolder.Should().Be("/tmp/old-output");
        settingsService.SavedSettings.Should().BeNull();
    }

    [Fact]
    public async Task OpenSettingsCommand_WhenStorageFails_ShouldExposeDanishErrorWithoutThrowing()
    {
        var settingsDialog = new RecordingSettingsDialogService(new AppSettings
        {
            DefaultMarkdownOutputFolder = "/tmp/ny-outputmappe",
            ShowDocumentMediaThumbnails = false,
        });
        var viewModel = CreateViewModel(
            settingsDialogService: settingsDialog,
            settingsService: new FailingApplicationSettingsService());

        var action = () => viewModel.OpenSettingsCommand.ExecuteAsync(null);

        await action.Should().NotThrowAsync();
        viewModel.ErrorMessage.Should().Contain("Kunne ikke gemme indstillinger");
        viewModel.ErrorMessage.Should().Contain("/tmp/settings.json");
        viewModel.ErrorMessage.Should().Contain("prøv igen");
        viewModel.ShowDocumentMediaThumbnails.Should().BeTrue();
    }

    [Fact]
    public async Task OpenSettingsCommand_WhenDirtyWorkspaceSwitchIsCancelled_ShouldKeepOldWorkspace()
    {
        var oldFolder = CreateBiographyWorkspace("@I1@", "Anna Jensen", "anna.md");
        var newFolder = CreateBiographyWorkspace("@I2@", "Bo Jensen", "bo.md");
        var settingsService = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = oldFolder,
        });
        var viewModel = CreateViewModel(
            settingsService: settingsService,
            settingsDialogService: new RecordingSettingsDialogService(new AppSettings
            {
                DefaultMarkdownOutputFolder = newFolder,
            }),
            unsavedChangesDialogService: new RecordingUnsavedChangesDialogService(
                UnsavedChangesDecision.Annullér),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog());

        try
        {
            viewModel.SelectedPerson = viewModel.People.Single();
            viewModel.Editor!.MarkdownText += "\nUgemt tekst.";

            await viewModel.OpenSettingsCommand.ExecuteAsync(null);

            viewModel.StandardMarkdownOutputFolder.Should().Be(oldFolder);
            viewModel.People.Should().ContainSingle(person => person.RecordId == "@I1@");
            viewModel.Editor.Should().NotBeNull();
            viewModel.Editor!.IsDirty.Should().BeTrue();
            settingsService.SavedSettings.Should().BeNull();
        }
        finally
        {
            Directory.Delete(oldFolder, recursive: true);
            Directory.Delete(newFolder, recursive: true);
        }
    }

    [Fact]
    public async Task OpenSettingsCommand_WhenDirtyWorkspaceIsDiscarded_ShouldActivateNewWorkspace()
    {
        var oldFolder = CreateBiographyWorkspace("@I1@", "Anna Jensen", "anna.md");
        var newFolder = CreateBiographyWorkspace("@I2@", "Bo Jensen", "bo.md");
        var settingsService = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = oldFolder,
        });
        var viewModel = CreateViewModel(
            settingsService: settingsService,
            settingsDialogService: new RecordingSettingsDialogService(new AppSettings
            {
                DefaultMarkdownOutputFolder = newFolder,
            }),
            unsavedChangesDialogService: new RecordingUnsavedChangesDialogService(
                UnsavedChangesDecision.Kassér),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog());

        try
        {
            viewModel.SelectedPerson = viewModel.People.Single();
            viewModel.Editor!.MarkdownText += "\nDenne tekst skal kasseres.";

            await viewModel.OpenSettingsCommand.ExecuteAsync(null);

            viewModel.StandardMarkdownOutputFolder.Should().Be(newFolder);
            viewModel.People.Should().ContainSingle(person => person.RecordId == "@I2@");
            viewModel.People.Should().NotContain(person => person.RecordId == "@I1@");
            viewModel.Editor.Should().NotBeNull();
            viewModel.Editor!.IsDirty.Should().BeFalse();
            viewModel.HasDirtyEditors.Should().BeFalse();
            File.ReadAllText(Path.Combine(oldFolder, "anna.md"))
                .Should().NotContain("Denne tekst skal kasseres.");
        }
        finally
        {
            Directory.Delete(oldFolder, recursive: true);
            Directory.Delete(newFolder, recursive: true);
        }
    }

    [Fact]
    public async Task OpenSettingsCommand_WhenDirtyWorkspaceIsSaved_ShouldPersistBeforeActivatingNewWorkspace()
    {
        var oldFolder = CreateBiographyWorkspace("@I1@", "Anna Jensen", "anna.md");
        var newFolder = CreateBiographyWorkspace("@I2@", "Bo Jensen", "bo.md");
        var viewModel = CreateViewModel(
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = oldFolder,
            }),
            settingsDialogService: new RecordingSettingsDialogService(new AppSettings
            {
                DefaultMarkdownOutputFolder = newFolder,
            }),
            unsavedChangesDialogService: new RecordingUnsavedChangesDialogService(
                UnsavedChangesDecision.Gem),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog());

        try
        {
            viewModel.SelectedPerson = viewModel.People.Single();
            viewModel.Editor!.MarkdownText += "\nTekst gemt før skift.";

            await viewModel.OpenSettingsCommand.ExecuteAsync(null);

            File.ReadAllText(Path.Combine(oldFolder, "anna.md"))
                .Should().Contain("Tekst gemt før skift.");
            viewModel.StandardMarkdownOutputFolder.Should().Be(newFolder);
            viewModel.People.Should().ContainSingle(person => person.RecordId == "@I2@");
            viewModel.HasDirtyEditors.Should().BeFalse();
        }
        finally
        {
            Directory.Delete(oldFolder, recursive: true);
            Directory.Delete(newFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_AfterWorkspaceSwitch_ShouldUseOnlyNewWorkspace()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "0 @I2@ INDI",
            "1 NAME Bo /Jensen/",
            "0 TRLR");
        var oldFolder = CreateBiographyWorkspace("@I1@", "Anna Jensen", "anna.md");
        var newFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(newFolder);
        var oldContent = File.ReadAllText(Path.Combine(oldFolder, "anna.md"));
        var exporter = new RecordingMarkdownBiographyExportService();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = oldFolder,
            }),
            settingsDialogService: new RecordingSettingsDialogService(new AppSettings
            {
                DefaultMarkdownOutputFolder = newFolder,
            }),
            markdownBiographyExportService: exporter,
            markdownDocumentCatalog: new FileSystemMarkdownDocumentCatalog());

        try
        {
            await viewModel.OpenSettingsCommand.ExecuteAsync(null);
            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            exporter.LastOutputFolder.Should().Be(newFolder);
            viewModel.People.Should().ContainSingle();
            viewModel.People[0].MarkdownFilePath.Should().StartWith(newFolder);
            File.ReadAllText(Path.Combine(oldFolder, "anna.md")).Should().Be(oldContent);
            Directory.Exists(Path.Combine(newFolder, ".slaegtsassistent", "gedcom"))
                .Should().BeTrue();
        }
        finally
        {
            Directory.Delete(oldFolder, recursive: true);
            Directory.Delete(newFolder, recursive: true);
        }
    }

    [Fact]
    public async Task ExitApplicationCommand_ShouldCallApplicationControlService_WhenNothingIsDirty()
    {
        var applicationControlService = new RecordingApplicationControlService();
        var viewModel = CreateViewModel(applicationControlService: applicationControlService);

        await viewModel.ExitApplicationCommand.ExecuteAsync(null);

        applicationControlService.Calls.Should().Be(1);
    }

    [Fact]
    public async Task ExitApplicationCommand_ShouldNotExit_WhenUserCancelsUnsavedChanges()
    {
        using var file = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 SOUR SlaegtsAssistentTests",
            "1 GEDC",
            "2 VERS 5.5.1",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 TRLR");

        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var applicationControlService = new RecordingApplicationControlService();
        var viewModel = CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(file.Path),
            gedcomLoader: new RecordingGedcomLoader(path => new GedcomLoader().Load(path)),
            settingsService: new RecordingApplicationSettingsService(new AppSettings
            {
                DefaultMarkdownOutputFolder = outputFolder,
            }),
            applicationControlService: applicationControlService,
            unsavedChangesDialogService: new RecordingUnsavedChangesDialogService(UnsavedChangesDecision.Annullér));

        await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
        viewModel.Editor!.MarkdownText = "# Ændret";

        await viewModel.ExitApplicationCommand.ExecuteAsync(null);

        applicationControlService.Calls.Should().Be(0);
        viewModel.HasDirtyEditors.Should().BeTrue();
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldNotCommitPartialImport_WhenUserRejectsReport()
    {
        using var gedcom = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 INDI",
            "1 NAME Mangler /Id/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var export = new RecordingMarkdownBiographyExportService();
        var snapshot = new RecordingGedcomSnapshotStore();
        var partialDialog = new RecordingPartialImportDialogService(false);

        try
        {
            var viewModel = CreateViewModel(
                gedcomLoader: new GedcomLoader(),
                gedcomFilePickerService: new FakeGedcomFilePickerService(gedcom.Path),
                settingsService: new RecordingApplicationSettingsService(new AppSettings
                {
                    DefaultMarkdownOutputFolder = outputFolder,
                }),
                markdownBiographyExportService: export,
                gedcomSnapshotStore: snapshot,
                partialImportDialogService: partialDialog);

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            partialDialog.Calls.Should().Be(1);
            partialDialog.LastReport!.SkippedRecords.Should().Be(1);
            export.Calls.Should().Be(0);
            snapshot.SaveCalls.Should().Be(0);
            viewModel.People.Should().BeEmpty();
            viewModel.SelectedGedcomFilePath.Should().BeNull();
            viewModel.ImportPhaseText.Should().Be("Afvist");
            viewModel.ErrorMessage.Should().Contain("Arbejdsområdets filer og aktive data er uændrede");
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldCommitAndPublishReport_WhenPartialImportIsAccepted()
    {
        using var gedcom = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 INDI",
            "1 NAME Mangler /Id/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var snapshot = new RecordingGedcomSnapshotStore();
        var partialDialog = new RecordingPartialImportDialogService(true);

        try
        {
            var viewModel = CreateViewModel(
                gedcomLoader: new GedcomLoader(),
                gedcomFilePickerService: new FakeGedcomFilePickerService(gedcom.Path),
                settingsService: new RecordingApplicationSettingsService(new AppSettings
                {
                    DefaultMarkdownOutputFolder = outputFolder,
                }),
                gedcomSnapshotStore: snapshot,
                partialImportDialogService: partialDialog);

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            snapshot.SaveCalls.Should().Be(1);
            viewModel.People.Should().ContainSingle(person => person.RecordId == "@I1@");
            viewModel.ImportSummaryText.Should().Be(
                "Importerede: 1 · Med advarsler: 0 · Oversprungne: 1 · Fatale: 0");
            viewModel.ImportDiagnostics.Should().ContainSingle();
            viewModel.HasImportDiagnostics.Should().BeTrue();
            viewModel.ImportPhaseText.Should().Be("Færdig");
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task ImportDiagnostics_ShouldFilterAndNavigateToRelevantPerson()
    {
        using var gedcom = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "ugyldig linje",
            "1 UKENDT Bevares",
            "0 @I2@ INDI",
            "1 NAME Bent /Jensen/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);

        try
        {
            var viewModel = CreateViewModel(
                gedcomLoader: new GedcomLoader(),
                gedcomFilePickerService: new FakeGedcomFilePickerService(gedcom.Path),
                settingsService: new RecordingApplicationSettingsService(new AppSettings
                {
                    DefaultMarkdownOutputFolder = outputFolder,
                }),
                partialImportDialogService: new RecordingPartialImportDialogService(true));

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            viewModel.ImportDiagnostics.Should().HaveCount(2);
            viewModel.SelectedDiagnosticSeverityFilter = "Fejl";
            viewModel.ImportDiagnostics.Should().ContainSingle(item => item.Message.Contains("ugyldig syntaks"));
            viewModel.SelectedPerson = viewModel.People.Single(person => person.RecordId == "@I2@");
            viewModel.SelectedImportDiagnostic = viewModel.ImportDiagnostics.Single();
            viewModel.SelectedPerson!.RecordId.Should().Be("@I1@");
            viewModel.SelectedDiagnosticSeverityFilter = "Advarsler";
            viewModel.ImportDiagnostics.Should().ContainSingle(item => item.Message.Contains("UKENDT"));
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public async Task ImportDiagnostics_ShouldSummarizeMacFamilyTreeMetadataInDialogAndReport()
    {
        using var gedcom = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @TF1@ _PTF",
            "0 @TF2@ _PTF",
            "0 @P1@ _PLAC",
            "0 @P2@ _PLAC",
            "0 @T1@ _STE",
            "0 @T2@ _STE",
            "0 @T1@ _STE",
            "0 @T2@ _STE",
            "0 @F1@ _STF",
            "0 @F2@ _STF",
            "0 @F1@ _STF",
            "0 @F2@ _STF",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/",
            "0 @I1@ INDI",
            "1 NAME Første /Dublet/",
            "0 @I1@ INDI",
            "1 NAME Anden /Dublet/",
            "0 TRLR");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var partialDialog = new RecordingPartialImportDialogService(true);

        try
        {
            var viewModel = CreateViewModel(
                gedcomLoader: new GedcomLoader(),
                gedcomFilePickerService: new FakeGedcomFilePickerService(gedcom.Path),
                settingsService: new RecordingApplicationSettingsService(new AppSettings
                {
                    DefaultMarkdownOutputFolder = outputFolder,
                }),
                partialImportDialogService: partialDialog);

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            partialDialog.Calls.Should().Be(1);
            partialDialog.LastReport!.SkippedRecords.Should().Be(6);
            partialDialog.LastReport.Diagnostics.Should().HaveCount(14);
            viewModel.People.Should().ContainSingle(person => person.RecordId == "@I1@");
            viewModel.ImportDiagnostics.Should().HaveCount(8);

            var summaries = GedcomDiagnosticViewModel.CreateSummaries(partialDialog.LastReport.Diagnostics);
            summaries.Select(item => item.DialogText).Should().Equal(viewModel.ImportDiagnostics.Select(item => item.DialogText));
            summaries.Should().ContainSingle(item =>
                item.DialogText == "_PTF: MacFamilyTree-metadatafeltet '_PTF' blev sprunget over; det påvirker ikke personposterne. Antal forekomster: 2. Konsekvens: Metadatafeltet blev ikke importeret; øvrige poster blev bevaret.");
            summaries.Should().ContainSingle(item =>
                item.DialogText == "_STE: Record-id forekommer flere gange i GEDCOM-filen. Antal forekomster: 2. Konsekvens: Den senere dubletpost blev sprunget over; den første post blev bevaret.");
            summaries.Should().ContainSingle(item =>
                item.Diagnostic.Tag == "_STF"
                && item.Diagnostic.Kind == GedcomDiagnosticKind.DuplicateMacFamilyTreeMetadata
                && item.Occurrences == 2);
            summaries.Where(item => item.Occurrences > 1).Should().OnlyContain(item =>
                item.RecordId == null && !item.LocationText.Contains("linje") && !item.DialogText.Contains("Linje"));
            summaries.Where(item => item.Diagnostic.Tag == "INDI").Should().HaveCount(2)
                .And.OnlyContain(item => item.RecordId == "@I1@" && item.Occurrences == 1);

            viewModel.SelectedDiagnosticSeverityFilter = "Advarsler";
            viewModel.ImportDiagnostics.Should().HaveCount(4);
            viewModel.SelectedDiagnosticSeverityFilter = "Fejl";
            viewModel.ImportDiagnostics.Should().HaveCount(4);
            viewModel.ImportDiagnostics.Count(item => item.Diagnostic.Tag == "INDI").Should().Be(2);
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    [Fact]
    public void ShowGedcomHelpCommand_ShouldOpenGedcomHelp()
    {
        var helpService = new RecordingGedcomHelpService();
        var viewModel = CreateViewModel(gedcomHelpService: helpService);

        viewModel.ShowGedcomHelpCommand.Execute(null);

        helpService.ShowCount.Should().Be(1);
    }

    private sealed class RecordingGedcomHelpService : IGedcomHelpService
    {
        public int ShowCount { get; private set; }

        public void Show() => ShowCount++;
    }

    [Fact]
    public async Task SelectGedcomFileCommand_ShouldPublishFatalReportWithoutCommit()
    {
        using var validGedcom = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I0@ INDI",
            "1 NAME Eksisterende /Person/",
            "0 TRLR");
        using var fatalGedcom = CreateTemporaryGedcomFile(
            "0 HEAD",
            "1 CHAR UTF-8",
            "0 @I1@ INDI",
            "1 NAME Anna /Jensen/");
        var outputFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputFolder);
        var snapshot = new RecordingGedcomSnapshotStore();
        var partialDialog = new RecordingPartialImportDialogService(true);

        try
        {
            var viewModel = CreateViewModel(
                gedcomLoader: new GedcomLoader(),
                gedcomFilePickerService: new SequencedGedcomFilePickerService(
                    [validGedcom.Path, fatalGedcom.Path]),
                settingsService: new RecordingApplicationSettingsService(new AppSettings
                {
                    DefaultMarkdownOutputFolder = outputFolder,
                }),
                gedcomSnapshotStore: snapshot,
                partialImportDialogService: partialDialog);

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);
            viewModel.People.Should().ContainSingle(person => person.RecordId == "@I0@");

            await viewModel.SelectGedcomFileCommand.ExecuteAsync(null);

            partialDialog.Calls.Should().Be(0);
            snapshot.SaveCalls.Should().Be(1);
            viewModel.ImportPhaseText.Should().Be("Fejl");
            viewModel.ImportSummaryText.Should().Be(
                "Importerede: 0 · Med advarsler: 0 · Oversprungne: 0 · Fatale: 1");
            viewModel.ImportDiagnostics.Should().ContainSingle(item =>
                item.Severity == GedcomDiagnosticSeverity.Fatal
                && item.Diagnostic.Tag == "TRLR");
            viewModel.People.Should().ContainSingle(person => person.RecordId == "@I0@");
            viewModel.SelectedGedcomFilePath.Should().Be(validGedcom.Path);
        }
        finally
        {
            Directory.Delete(outputFolder, recursive: true);
        }
    }

    private static MainWindowViewModel CreateViewModel(
        IGedcomLoader? gedcomLoader = null,
        IGedcomFilePickerService? gedcomFilePickerService = null,
        IFolderPickerService? folderPickerService = null,
        IApplicationSettingsService? settingsService = null,
        ISettingsDialogService? settingsDialogService = null,
        IUserDialogService? userDialogService = null,
        IUnsavedChangesDialogService? unsavedChangesDialogService = null,
        IApplicationControlService? applicationControlService = null,
        IMarkdownBiographyExportService? markdownBiographyExportService = null,
        IMarkdownFileStore? markdownFileStore = null,
        IMarkdownDocumentCatalog? markdownDocumentCatalog = null,
        IGedcomDifferenceDialogService? gedcomDifferenceDialogService = null,
        IGedcomSnapshotStore? gedcomSnapshotStore = null,
        IPartialImportDialogService? partialImportDialogService = null,
        IGedcomHelpService? gedcomHelpService = null,
        IGedcomValidationService? gedcomValidationService = null)
    {
        return new MainWindowViewModel(
            gedcomLoader ?? new RecordingGedcomLoader(path => new GedcomLoader().Load(path)),
            gedcomFilePickerService ?? new FakeGedcomFilePickerService(null),
            folderPickerService ?? new RecordingFolderPickerService(null),
            settingsService ?? new RecordingApplicationSettingsService(new AppSettings()),
            settingsDialogService ?? new RecordingSettingsDialogService(null),
            userDialogService ?? new NullUserDialogService(),
            unsavedChangesDialogService ?? new RecordingUnsavedChangesDialogService(UnsavedChangesDecision.Annullér),
            applicationControlService ?? new RecordingApplicationControlService(),
            markdownBiographyExportService ?? new RecordingMarkdownBiographyExportService(),
            markdownFileStore ?? new RecordingMarkdownFileStore(),
            markdownDocumentCatalog,
            gedcomDifferenceDialogService,
            gedcomSnapshotStore: gedcomSnapshotStore,
            partialImportDialogService: partialImportDialogService,
            gedcomHelpService: gedcomHelpService,
            gedcomValidationService: gedcomValidationService);
    }

    private static TemporaryGedcomFile CreateTwoPersonGedcomFile() => CreateTemporaryGedcomFile(
        "0 HEAD",
        "1 SOUR SlaegtsAssistentTests",
        "1 GEDC",
        "2 VERS 5.5.1",
        "1 CHAR UTF-8",
        "0 @I2@ INDI",
        "1 NAME Bo /Jensen/",
        "0 @I1@ INDI",
        "1 NAME Anna /Jensen/",
        "1 SEX F",
        "0 TRLR");

    private static MainWindowViewModel CreateRealStorageViewModel(string gedcomPath, string outputFolder,
        IGedcomValidationService? gedcomValidationService = null)
    {
        var settings = new RecordingApplicationSettingsService(new AppSettings
        {
            DefaultMarkdownOutputFolder = outputFolder,
        });
        return CreateViewModel(
            gedcomFilePickerService: new FakeGedcomFilePickerService(gedcomPath),
            settingsService: settings,
            markdownBiographyExportService: new MarkdownBiographyExportService(settings),
            markdownFileStore: new FileSystemMarkdownFileStore(),
            gedcomValidationService: gedcomValidationService);
    }

    private static TemporaryGedcomFile CreateTemporaryGedcomFile(params string[] lines)
    {
        var filePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.ged");
        File.WriteAllLines(filePath, lines);
        return new TemporaryGedcomFile(filePath);
    }

    private static string CreateBiographyWorkspace(string recordId, string displayName, string fileName)
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var metadata = new BiographyDocumentMetadata(
            1,
            recordId,
            displayName,
            new BiographyFactsSnapshot(displayName, null, null, null, null, null, []));
        File.WriteAllText(
            Path.Combine(folder, fileName),
            BiographyDocumentSerializer.Serialize(metadata, $"# {displayName}\n"));
        return folder;
    }

    private static Dictionary<string, byte[]> SnapshotFiles(string folder)
    {
        return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .ToDictionary(
                path => Path.GetRelativePath(folder, path),
                File.ReadAllBytes,
                StringComparer.Ordinal);
    }

    private static TemporaryGedcomFile CreateTemporaryGedcomFileWithoutExtension(params string[] lines)
    {
        var filePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        File.WriteAllLines(filePath, lines);
        return new TemporaryGedcomFile(filePath);
    }

    private sealed class FakeGedcomFilePickerService : IGedcomFilePickerService
    {
        private readonly string? _path;

        public FakeGedcomFilePickerService(string? path)
        {
            _path = path;
        }

        public string? LastSuggestedStartFolder { get; private set; }

        public Task<string?> PickGedcomFileAsync(string? suggestedStartFolder)
        {
            LastSuggestedStartFolder = suggestedStartFolder;
            return Task.FromResult(_path);
        }
    }

    private sealed class SequencedGedcomFilePickerService : IGedcomFilePickerService
    {
        private readonly Queue<string?> _paths;

        public SequencedGedcomFilePickerService(IEnumerable<string?> paths)
        {
            _paths = new Queue<string?>(paths);
        }

        public Task<string?> PickGedcomFileAsync(string? suggestedStartFolder)
        {
            return Task.FromResult(_paths.Dequeue());
        }
    }

    private sealed class RecordingFolderPickerService : IFolderPickerService
    {
        private readonly string? _folderToReturn;

        public RecordingFolderPickerService(string? folderToReturn)
        {
            _folderToReturn = folderToReturn;
        }

        public int Calls { get; private set; }

        public string? LastSuggestedStartFolder { get; private set; }

        public Task<string?> PickFolderAsync(string title, string? suggestedStartFolder)
        {
            Calls++;
            LastSuggestedStartFolder = suggestedStartFolder;
            return Task.FromResult(_folderToReturn);
        }
    }

    private sealed class RecordingApplicationSettingsService : IApplicationSettingsService
    {
        private readonly AppSettings _loadedSettings;

        public RecordingApplicationSettingsService(AppSettings loadedSettings)
        {
            _loadedSettings = loadedSettings;
        }

        public AppSettings? SavedSettings { get; private set; }

        public AppSettings Load()
        {
            return new AppSettings
            {
                DefaultGedcomInputFolder = _loadedSettings.DefaultGedcomInputFolder,
                DefaultMarkdownOutputFolder = _loadedSettings.DefaultMarkdownOutputFolder,
                GlobalBiographyTemplatePath = _loadedSettings.GlobalBiographyTemplatePath,
                Theme = _loadedSettings.Theme,
                ShowDocumentMediaThumbnails = _loadedSettings.ShowDocumentMediaThumbnails,
            };
        }

        public void Save(AppSettings settings)
        {
            SavedSettings = new AppSettings
            {
                DefaultGedcomInputFolder = settings.DefaultGedcomInputFolder,
                DefaultMarkdownOutputFolder = settings.DefaultMarkdownOutputFolder,
                GlobalBiographyTemplatePath = settings.GlobalBiographyTemplatePath,
                Theme = settings.Theme,
                ShowDocumentMediaThumbnails = settings.ShowDocumentMediaThumbnails,
            };
        }
    }

    private sealed class FailingApplicationSettingsService : IApplicationSettingsService
    {
        public AppSettings Load() => new();

        public void Save(AppSettings settings)
        {
            throw new AtomicFileWriteException(
                "/tmp/settings.json",
                new IOException("Simuleret skrivefejl."));
        }
    }

    private sealed class RecordingSettingsDialogService : ISettingsDialogService
    {
        private readonly AppSettings? _result;

        public RecordingSettingsDialogService(AppSettings? result)
        {
            _result = result;
        }

        public int Calls { get; private set; }

        public Task<AppSettings?> EditSettingsAsync(AppSettings currentSettings)
        {
            Calls++;
            return Task.FromResult(_result);
        }
    }

    private sealed class RecordingMarkdownBiographyExportService : IMarkdownBiographyExportService
    {
        public int Calls { get; private set; }

        public string? LastOutputFolder { get; private set; }

        public void WriteBiographies(FamilyTree familyTree, string outputDirectory)
        {
            Calls++;
            LastOutputFolder = outputDirectory;
        }

        public string GenerateBiography(
            FamilyTree familyTree,
            Person person,
            string outputDirectory)
        {
            return new BiographyTemplateMarkdownGenerator().Generate(person);
        }
    }

    private sealed class PartiallyFailingMarkdownBiographyExportService : IMarkdownBiographyExportService
    {
        public void WriteBiographies(FamilyTree familyTree, string outputDirectory)
        {
            File.WriteAllText(Path.Combine(outputDirectory, "delvis-oprettet.md"), "Delvist indhold");
            throw new IOException("Simuleret fejl under gennemførelsen.");
        }

        public string GenerateBiography(FamilyTree familyTree, Person person, string outputDirectory)
        {
            return new BiographyTemplateMarkdownGenerator().Generate(person);
        }
    }

    private sealed class InvalidCandidateMarkdownBiographyExportService : IMarkdownBiographyExportService
    {
        public int WriteCalls { get; private set; }

        public void WriteBiographies(FamilyTree familyTree, string outputDirectory)
        {
            WriteCalls++;
        }

        public string GenerateBiography(FamilyTree familyTree, Person person, string outputDirectory)
        {
            return "# Kandidat uden metadata\n";
        }
    }

    private sealed class RecordingGedcomDifferenceDialogService : IGedcomDifferenceDialogService
    {
        public int Calls { get; private set; }

        public IReadOnlyList<GedcomDifferenceReviewItem> LastDifferences { get; private set; } = [];

        public Task<IReadOnlyDictionary<string, bool>?> ShowAsync(
            IReadOnlyList<GedcomDifferenceReviewItem> differences)
        {
            Calls++;
            LastDifferences = differences;
            return Task.FromResult<IReadOnlyDictionary<string, bool>?>(null);
        }
    }

    private sealed class BlockingGedcomDifferenceDialogService : IGedcomDifferenceDialogService
    {
        private readonly TaskCompletionSource<IReadOnlyDictionary<string, bool>?> _completion = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Started { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyDictionary<string, bool>?> ShowAsync(
            IReadOnlyList<GedcomDifferenceReviewItem> differences)
        {
            Started.TrySetResult();
            return _completion.Task;
        }

        public void Complete(IReadOnlyDictionary<string, bool>? result)
        {
            _completion.TrySetResult(result);
        }
    }

    private sealed class ChoosingGedcomDifferenceDialogService : IGedcomDifferenceDialogService
        {
            private readonly bool _useGedcom;

            public ChoosingGedcomDifferenceDialogService(bool useGedcom)
            {
                _useGedcom = useGedcom;
            }

            public IReadOnlyList<GedcomDifferenceReviewItem> LastDifferences { get; private set; } = [];

            public Task<IReadOnlyDictionary<string, bool>?> ShowAsync(
                IReadOnlyList<GedcomDifferenceReviewItem> differences)
            {
                LastDifferences = differences;
                return Task.FromResult<IReadOnlyDictionary<string, bool>?>(
                    differences.ToDictionary(item => item.Key, _ => _useGedcom, StringComparer.Ordinal));
            }
    }

    private sealed class PathChoosingGedcomDifferenceDialogService(string selectedPath)
        : IGedcomDifferenceDialogService
    {
        public IReadOnlyList<GedcomDifferenceReviewItem> LastDifferences { get; private set; } = [];

        public Task<IReadOnlyDictionary<string, bool>?> ShowAsync(
            IReadOnlyList<GedcomDifferenceReviewItem> differences)
        {
            LastDifferences = differences;
            return Task.FromResult<IReadOnlyDictionary<string, bool>?>(differences.ToDictionary(
                item => item.Key,
                item => string.Equals(item.StructuredDifference?.Path, selectedPath, StringComparison.Ordinal),
                StringComparer.Ordinal));
        }
    }

    private sealed class ThrowingGedcomSnapshotStore : IGedcomSnapshotStore
    {
        public GedcomSnapshot? Load(string? outputDirectory)
        {
            throw new GedcomSnapshotException("Snapshot er ugyldigt.");
        }

        public void Save(string outputDirectory, string sourcePath, FamilyTree familyTree)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class RecordingGedcomSnapshotStore : IGedcomSnapshotStore
    {
        public int SaveCalls { get; private set; }

        public GedcomSnapshot? Load(string? outputDirectory) => null;

        public void Save(string outputDirectory, string sourcePath, FamilyTree familyTree)
        {
            SaveCalls++;
        }
    }

    private sealed class FailingSaveGedcomSnapshotStore : IGedcomSnapshotStore
    {
        public GedcomSnapshot? Load(string? outputDirectory) => null;

        public void Save(string outputDirectory, string sourcePath, FamilyTree familyTree)
        {
            var snapshotDirectory = Path.Combine(outputDirectory, ".slaegtsassistent", "gedcom");
            Directory.CreateDirectory(snapshotDirectory);
            File.WriteAllText(Path.Combine(snapshotDirectory, "manifest.json"), "delvist snapshot");
            throw new GedcomSnapshotException("Simuleret snapshotfejl.");
        }
    }

    private sealed class RecordingUnsavedChangesDialogService : IUnsavedChangesDialogService
    {
        private readonly UnsavedChangesDecision _result;

        public RecordingUnsavedChangesDialogService(UnsavedChangesDecision result)
        {
            _result = result;
        }

        public int Calls { get; private set; }

        public Task<UnsavedChangesDecision> AskAsync()
        {
            Calls++;
            return Task.FromResult(_result);
        }
    }

    private sealed class RecordingPartialImportDialogService(bool result) : IPartialImportDialogService
    {
        public int Calls { get; private set; }

        public GedcomImportReport? LastReport { get; private set; }

        public Task<bool> ConfirmAsync(GedcomImportReport report)
        {
            Calls++;
            LastReport = report;
            return Task.FromResult(result);
        }
    }

    private sealed class RecordingApplicationControlService : IApplicationControlService
    {
        public int Calls { get; private set; }

        public void Exit()
        {
            Calls++;
        }
    }

    private sealed class RecordingMarkdownFileStore : IMarkdownFileStore
    {
        private readonly Func<string, string> _read;

        public RecordingMarkdownFileStore(Func<string, string>? read = null)
        {
            _read = read ?? (_ => string.Empty);
        }

        public string? LastReadPath { get; private set; }
        public string? LastWritePath { get; private set; }
        public string? LastWriteContent { get; private set; }
        public List<(string Path, string Content)> Writes { get; } = [];

        public string Read(string path)
        {
            LastReadPath = path;
            return _read(path);
        }

        public void Write(string path, string content)
        {
            LastWritePath = path;
            LastWriteContent = content;
            Writes.Add((path, content));
        }
    }

    private sealed class FailingMarkdownFileStore : IMarkdownFileStore
    {
        public string Read(string path) => "# Oprindelig tekst";

        public void Write(string path, string content)
        {
            throw new IOException("Simuleret skrivefejl.");
        }
    }

    private sealed class FailingSecondWriteFileStore : IMarkdownFileStore
    {
        private int _writes;
        public string Read(string path) => File.ReadAllText(path);
        public void Write(string path, string content)
        {
            if (++_writes == 2)
            {
                throw new IOException("Simuleret skrivefejl.");
            }
            new FileSystemMarkdownFileStore().Write(path, content);
        }
    }

    private sealed class NullUserDialogService : IUserDialogService
    {
        public Task ShowInformationAsync(string title, string message)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingGedcomLoader : IGedcomLoader
    {
        private readonly Func<string, FamilyTree> _load;

        public RecordingGedcomLoader(Func<string, FamilyTree> load)
        {
            _load = load;
        }

        public int Calls { get; private set; }

        public string? LastPath { get; private set; }

        public FamilyTree Load(string filePath, FamilyTree? existingTree = null)
        {
            Calls++;
            LastPath = filePath;
            return _load(filePath);
        }
    }

    private sealed class BlockingGedcomLoader(string sourcePath) : IGedcomLoader
    {
        private readonly ManualResetEventSlim _release = new(false);

        public TaskCompletionSource Started { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public int Calls { get; private set; }

        public FamilyTree Load(string filePath, FamilyTree? existingTree = null)
        {
            Calls++;
            Started.TrySetResult();
            _release.Wait(TimeSpan.FromSeconds(10));
            return new GedcomLoader().Load(sourcePath);
        }

        public void Release() => _release.Set();
    }

    private sealed class ThrowingGedcomLoader : IGedcomLoader
    {
        private readonly Exception _exception;

        public ThrowingGedcomLoader(Exception exception)
        {
            _exception = exception;
        }

        public FamilyTree Load(string filePath, FamilyTree? existingTree = null)
        {
            throw _exception;
        }
    }

    private sealed class TemporaryGedcomFile : IDisposable
    {
        public TemporaryGedcomFile(string path)
        {
            Path = path;
        }

        public string Path { get; }

        public void Dispose()
        {
            if (File.Exists(Path))
            {
                File.Delete(Path);
            }
        }
    }
}
