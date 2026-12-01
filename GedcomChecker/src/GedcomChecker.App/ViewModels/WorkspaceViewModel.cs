using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GedcomChecker.Core;

namespace GedcomChecker.App.ViewModels;

public sealed partial class WorkspaceViewModel : ObservableObject
{
    private static readonly string[] FindingLabels = ["AllFindings", "Syntax", "Semantic"];
    private static readonly string[] SeverityLabels = ["AllFindings", "Errors", "Warnings", "Tips"];
    private static readonly string[] AdviceLabels = ["AllAdvice", "TopicCensus", "TopicEvents", "TopicPlaces", "TopicSources", "TopicNames"];
    private static readonly string[] ScoreLabels = ["AllPeople", "Under50", "Middle", "High", "Skipped"];
    private readonly IWorkspaceFiles files;
    private readonly Validator validator = new();
    private readonly Dictionary<AdvisorGroup, AdvisorVariant> choices = [];
    private readonly HashSet<Finding> expandedGroups = new(ReferenceEqualityComparer.Instance);
    private IReadOnlyList<FindingRow> findingRows = [];
    private IReadOnlyList<AdviceRow> adviceRows = [];
    private IReadOnlyList<ScoreRow> scoreRows = [];
    private Analysis? analysis;
    private string? path;
    private GedcomVersion? versionOverride;
    private string statusKey = "StatusEmpty";
    private Func<Task>? retryExport;
    private object[] statusArguments = [];
    private CancellationTokenSource? currentAnalysis;

    public WorkspaceViewModel(IWorkspaceFiles files)
    {
        this.files = files;
        ScoreToggles = Enum.GetValues<ScoreCategory>().Select(category => new ScoreToggle(category, CalculateScores)).ToArray();
        Refresh();
    }

    [ObservableProperty] private Texts texts = new();
    [ObservableProperty] private bool busy;
    [ObservableProperty] private int activeTab;
    [ObservableProperty] private int versionIndex;
    [ObservableProperty] private int findingFilter;
    [ObservableProperty] private int severityFilter;
    [ObservableProperty] private int topicFilter;
    [ObservableProperty] private int scoreFilter;
    [ObservableProperty] private int strictnessIndex = 1;
    [ObservableProperty] private bool syntaxEnabled = true;
    [ObservableProperty] private bool semanticEnabled = true;
    [ObservableProperty] private string search = "";
    [ObservableProperty] private ObservableCollection<FindingListItem> findingEntries = [];
    [ObservableProperty] private IReadOnlyList<AdviceRow> advice = [];
    [ObservableProperty] private IReadOnlyList<ScoreRow> people = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InspectedFinding), nameof(SelectedFinding), nameof(HasFindingSelection), nameof(HasFindingLine))]
    private FindingListItem? selectedFindingEntry;
    [ObservableProperty] private AdviceRow? selectedAdvice;
    [ObservableProperty] private ScoreRow? selectedPerson;
    [ObservableProperty] private IReadOnlyList<VariantRow> variants = [];
    [ObservableProperty] private VariantRow? selectedVariant;
    [ObservableProperty] private AffectedRow? selectedRecord;
    [ObservableProperty] private IReadOnlyList<AffectedRow> affectedRecords = [];

    public IReadOnlyList<string> Versions { get; } = Enum.GetValues<GedcomVersion>().Select(GedcomVersions.Name).ToArray();
    public IReadOnlyList<ScoreToggle> ScoreToggles { get; }
    public IReadOnlyList<FilterRow> StrictnessOptions { get; } = CreateOptions(3);
    public IReadOnlyList<FilterRow> FindingFilters { get; } = CreateOptions(FindingLabels.Length);
    public IReadOnlyList<FilterRow> SeverityFilters { get; } = CreateOptions(SeverityLabels.Length);
    public IReadOnlyList<FilterRow> TopicFilters { get; } = CreateOptions(AdviceLabels.Length);
    public IReadOnlyList<FilterRow> ScoreFilters { get; } = CreateOptions(ScoreLabels.Length);
    public IReadOnlyList<Metric> ValidationMetrics => [
        new(Texts["People"], Number(analysis?.PersonCount)), new(Texts["Families"], Number(analysis?.FamilyCount)),
        new(Texts["Errors"], Number(findingRows.Count(row => row.Finding.Severity == Severity.Error)), "error"),
        new(Texts["Warnings"], Number(findingRows.Count(row => row.Finding.Severity == Severity.Warning)), "warning")
    ];
    public IReadOnlyList<Metric> ScoreMetrics
    {
        get
        {
            var scored = scoreRows.Where(row => row.Value.HasValue).ToArray();
            var average = scored.Length == 0 ? Texts["Unavailable"] :
                Texts.Get("ScoreLabel", Math.Round(scored.Average(row => row.Value!.Value)));
            return [new(Texts["Average"], average), new(Texts["Under50"], Number(scored.Count(row => row.Value < 50)), "warning"),
                new(Texts["WithoutSources"], Number(scoreRows.Count(row => !row.Person.HasSources))),
                new(Texts["WithoutMedia"], Number(scoreRows.Count(row => !row.Person.HasMedia)))];
        }
    }

    public string Status
    {
        get
        {
            if (analysis is null || path is null)
                return Texts["StatusEmpty"];
            var sourceVersion = analysis.Document.DeclaredVersion;
            var profile = GedcomVersions.Name(analysis.Version);
            var sameProfile = GedcomVersions.FromDeclaration(sourceVersion) == analysis.Version;
            return Texts.Get(sameProfile ? "StatusFile" : "StatusFileProfile", Path.GetFileName(path),
                analysis.Document.Lines.Count, analysis.Document.Encoding,
                string.IsNullOrWhiteSpace(sourceVersion) ? Texts["Undeclared"] : sourceVersion, profile);
        }
    }

    public string StatusNote => Texts.Get(statusKey, statusArguments);
    public bool IsProcessing => statusKey is "Busy" or "ExportBusy";
    public bool HasExportCollision => statusKey == "SaveCollision";
    public bool CanExportReport => CanWork && HasAnalysis;
    public bool CanSaveShownAdvice => CanExportReport && !AdviceEmpty;
    public bool HasAnalysis => analysis is not null;
    public bool CanWork => !Busy;
    public bool CanSelectVersion => HasAnalysis && CanWork;
    public bool English => Texts.Culture.Name == "en";
    public bool Danish => !English;
    public bool ShowValidation => ActiveTab == 0;
    public bool ShowAdvice => ActiveTab == 1;
    public bool ShowCompleteness => ActiveTab == 2;
    public bool FindingsEmpty => FindingEntries.Count == 0;
    public bool AdviceEmpty => Advice.Count == 0;
    public bool PeopleEmpty => People.Count == 0;
    public FindingRow? InspectedFinding => SelectedFindingEntry?.Row;
    public FindingRow? SelectedFinding => SelectedFindingEntry is { IsGroup: false } entry ? entry.Row : null;
    public bool HasFindingSelection => SelectedFindingEntry is not null;
    public bool HasFindingLine => SelectedFinding?.HasLine == true;
    public bool HasAdviceSelection => SelectedAdvice is not null;
    public bool HasPersonSelection => SelectedPerson is not null;
    public bool CanClearFindingFilters => FindingsEmpty && findingRows.Count > 0;
    public bool CanShowAllAdvice => AdviceEmpty && adviceRows.Any(row => row.Group.IsVisible(Strictness.Pedantic));
    public bool CanClearSearch => PeopleEmpty && scoreRows.Count > 0 && !string.IsNullOrWhiteSpace(Search);
    public bool CanClearScoreFilter => PeopleEmpty && scoreRows.Count > 0 && ScoreFilter > 0 && !CanClearSearch;
    public string FindingPrompt => Texts[findingRows.Count == 0 ? "NoFindings" : "EmptyFindings"];
    public string AdvicePrompt => Texts[adviceRows.Count == 0 ? "NoAdvice" : "EmptyAdvice"];
    public string PeoplePrompt => Texts[scoreRows.Count == 0 ? "NoPeople" :
        CanClearSearch ? "EmptyPeople" : "NoPeopleInScore"];
    public string TeacherComment => Texts[adviceRows.Count == 0 ? "TeacherClear" : "TeacherReview"];
    public string Recommendation => SelectedVariant is { Variant: var variant }
        ? Texts.Get("Recommended", Texts.Variant(variant)) : "";

    [RelayCommand(CanExecute = nameof(CanWork))]
    private async Task OpenAsync()
    {
        try
        {
            if (await files.OpenAsync(Texts) is { } chosen)
                await LoadAsync(chosen);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SetStatus("ReadFailed");
        }
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task RecheckAsync() => path is null ? Task.CompletedTask : LoadAsync(path, versionOverride);

    [RelayCommand] private void SwitchDanish() => SetLanguage(false);
    [RelayCommand] private void SwitchEnglish() => SetLanguage(true);
    [RelayCommand(CanExecute = nameof(HasAnalysis))] private void SelectValidation() => ActiveTab = 0;
    [RelayCommand(CanExecute = nameof(HasAnalysis))] private void SelectAdvice() => ActiveTab = 1;
    [RelayCommand(CanExecute = nameof(HasAnalysis))] private void SelectCompleteness() => ActiveTab = 2;

    [RelayCommand]
    private void ClearFindingFilters()
    {
        FindingFilter = SeverityFilter = 0;
        SyntaxEnabled = SemanticEnabled = true;
    }

    [RelayCommand]
    private void ShowAllAdvice()
    {
        TopicFilter = 0;
        StrictnessIndex = (int)Strictness.Pedantic;
    }

    [RelayCommand] private void ClearScoreFilter() => ScoreFilter = 0;

    [RelayCommand(CanExecute = nameof(CanRetryExport))]
    private Task RetryExportAsync() => retryExport?.Invoke() ?? Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportMarkdownAsync() => ExportAsync(ExportFormat.Markdown, false);
    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportJsonAsync() => ExportAsync(ExportFormat.Json, false);
    [RelayCommand(CanExecute = nameof(CanSaveChecklist))]
    private Task ChecklistMarkdownAsync() => ExportAsync(ExportFormat.Markdown, true);
    [RelayCommand(CanExecute = nameof(CanSaveChecklist))]
    private Task ChecklistCsvAsync() => ExportAsync(ExportFormat.Csv, true);

    [RelayCommand]
    private void ToggleSelectedFindingGroup() => ToggleFindingGroup(SelectedFindingEntry);

    [RelayCommand]
    private void ToggleFindingGroup(FindingListItem? group)
    {
        if (group is not { IsGroup: true })
            return;
        var index = FindingEntries.IndexOf(group);
        if (index < 0)
            return;

        SelectedFindingEntry = group;
        if (group.IsExpanded)
        {
            for (var i = 0; i < group.Occurrences.Count; i++)
                FindingEntries.RemoveAt(index + 1);
            expandedGroups.Remove(group.Row.Finding);
        }
        else
        {
            foreach (var occurrence in group.CreateChildren())
                FindingEntries.Insert(++index, occurrence);
            expandedGroups.Add(group.Row.Finding);
        }
        group.IsExpanded = !group.IsExpanded;
    }

    [RelayCommand(CanExecute = nameof(HasFindingLine))]
    private async Task ShowInFileAsync()
    {
        if (analysis is not null && path is not null && SelectedFinding?.Finding.Line is { } line)
            await files.ShowDocumentAsync(Texts, analysis.Document, Path.GetFileName(path), line);
    }

    [RelayCommand]
    private async Task ShowExampleAsync()
    {
        if (analysis is not null && path is not null && SelectedRecord is { } row)
            await files.ShowDocumentAsync(Texts, analysis.Document, Path.GetFileName(path), row.Record.Line);
    }

    private bool CanCopyReference() => CanWork && SelectedFinding is not null;

    [RelayCommand(CanExecute = nameof(CanCopyReference))]
    private async Task CopyReferenceAsync()
    {
        if (SelectedFinding is { } row)
        {
            var reference = Texts.Get("Reference", Path.GetFileName(path) ?? "", row.Line, row.Xref);
            if (row.StandardReference is { } standardReference)
                reference += Environment.NewLine + standardReference;
            await files.CopyAsync(reference);
            SetStatus("Copied");
        }
    }

    private bool CanCopyRecords() => CanWork && HasAdviceSelection;

    [RelayCommand(CanExecute = nameof(CanCopyRecords))]
    private async Task CopyRecordsAsync()
    {
        var ids = AffectedRecords.Select(item => item.Record.Xref).OfType<string>().Distinct();
        await files.CopyAsync(string.Join(Environment.NewLine, ids));
        SetStatus("Copied");
    }

    public Task LoadAsync(string filePath) => LoadAsync(filePath, null);

    private async Task LoadAsync(string filePath, GedcomVersion? requestedVersion)
    {
        var previous = currentAnalysis;
        previous?.Cancel();
        using var cancellation = new CancellationTokenSource();
        currentAnalysis = cancellation;
        Busy = true;
        SetStatus("Busy", Path.GetFileName(filePath));
        try
        {
            var result = await validator.AnalyzeAsync(filePath, requestedVersion, cancellation.Token);
            if (currentAnalysis != cancellation)
                return;
            analysis = result;
            path = filePath;
            versionOverride = requestedVersion;
            VersionIndex = (int)result.Version;
            choices.Clear();
            expandedGroups.Clear();
            Refresh();
            SetStatus("AnalysisComplete");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (currentAnalysis == cancellation)
            {
                if (analysis is not null)
                    VersionIndex = (int)analysis.Version;
                SetStatus("ReadFailed");
            }
        }
        finally
        {
            if (currentAnalysis == cancellation)
            {
                currentAnalysis = null;
                Busy = false;
            }
        }
    }

    private bool CanExport() => CanExportReport;
    private bool CanSaveChecklist() => CanSaveShownAdvice;
    private bool CanRetryExport() => CanWork && retryExport is not null;

    private Task ExportAsync(ExportFormat format, bool checklist)
    {
        if (analysis is null || path is null)
            return Task.CompletedTask;

        var snapshot = analysis;
        var selectedGroups = Advice.Select(row => row.Group).ToArray();
        var selectedChoices = new Dictionary<AdvisorGroup, AdvisorVariant>(choices);
        var language = Texts;
        var name = Path.GetFileName(path);
        var extension = format switch { ExportFormat.Json => ".json", ExportFormat.Csv => ".csv", _ => ".md" };
        var heading = language[checklist ? "Checklist" : "ReportTitle"];
        var suggestedName = Path.GetFileNameWithoutExtension(name) + " - " + heading + extension;
        return SaveExportAsync(format, heading, suggestedName, () => checklist
            ? ReportWriter.Checklist(selectedGroups, selectedChoices, format, language)
            : ReportWriter.Report(snapshot, name, format, language));
    }

    private async Task SaveExportAsync(ExportFormat format, string heading, string suggestedName, Func<string> makeContent)
    {
        Busy = true;
        try
        {
            var destination = await files.SaveAsync(Texts, heading, suggestedName, format);
            if (destination is null)
                return;
            SetStatus("ExportBusy");
            try
            {
                await Task.Run(() => ReportWriter.SaveNewAsync(destination, makeContent()));
                SetStatus("Saved", Path.GetFileName(destination));
            }
            catch (ExportDestinationExistsException)
            {
                var fileName = Path.GetFileName(destination);
                var newName = Path.GetFileNameWithoutExtension(fileName) + " (2)" + Path.GetExtension(suggestedName);
                retryExport = () => SaveExportAsync(format, heading, newName, makeContent);
                SetStatus("SaveCollision", fileName);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SetStatus("SaveFailed");
        }
        finally
        {
            Busy = false;
        }
    }

    private void SetLanguage(bool english)
    {
        if (English == english)
            return;
        Texts = new Texts(english);
        Refresh();
        OnPropertyChanged(nameof(English));
        OnPropertyChanged(nameof(Danish));
    }

    private void Refresh()
    {
        foreach (var toggle in ScoreToggles)
            toggle.Label = Texts[toggle.Category.ToString()];

        findingRows = analysis?.Findings.Where(finding => finding.Category != Category.Advisor)
            .Select(finding => new FindingRow(finding, Texts)).ToArray() ?? [];
        adviceRows = analysis?.Advice.Select(group => new AdviceRow(group, Texts)).ToArray() ?? [];
        CalculateScores();
        FilterFindings();
        FilterAdvice();
        SetOptions(StrictnessOptions, ["Mild", "Normal", "Pedantic"]);
        RefreshTopicCounts();
        NotifyOptions(nameof(ValidationMetrics), nameof(HasAnalysis), nameof(FindingPrompt), nameof(AdvicePrompt),
            nameof(PeoplePrompt), nameof(TeacherComment), nameof(Status), nameof(StatusNote), nameof(CanExportReport));
        NotifyCommands();
    }

    private void CalculateScores()
    {
        var enabled = ScoreToggles.Where(toggle => toggle.Enabled).Select(toggle => toggle.Category).ToHashSet();
        scoreRows = analysis?.People.Select(person => new ScoreRow(person, person.Calculate(enabled), enabled, Texts)).ToArray() ?? [];
        FilterPeople();
        OnPropertyChanged(nameof(ScoreMetrics));
    }

    private void FilterFindings()
    {
        var previous = SelectedFindingEntry;
        var groups = findingRows.Where(row => MatchesFinding(row, FindingFilter, SeverityFilter))
            .GroupBy(row => (row.Finding.Category, row.Finding.Severity, row.Rule, row.Finding.MessageKey, row.Message, row.StandardReference));

        var entries = new List<FindingListItem>();
        foreach (var group in groups)
        {
            var first = group.First();
            if (group.Skip(1).Any())
            {
                var entry = new FindingListItem(first, group.ToArray())
                {
                    IsExpanded = expandedGroups.Contains(first.Finding)
                };
                entries.Add(entry);
                if (entry.IsExpanded)
                    entries.AddRange(entry.CreateChildren());
            }
            else
            {
                entries.Add(new FindingListItem(first));
            }
        }

        FindingEntries = new ObservableCollection<FindingListItem>(entries);
        SelectedFindingEntry = entries.FirstOrDefault(entry => previous is not null &&
            ReferenceEquals(entry.Row.Finding, previous.Row.Finding) && entry.IsGroup == previous.IsGroup)
            ?? entries.FirstOrDefault();
        SetOptions(FindingFilters, FindingLabels, index => findingRows.Count(row =>
            MatchesFinding(row, index, SeverityFilter)), "FindingFilterCount");
        SetOptions(SeverityFilters, SeverityLabels, index => findingRows.Count(row =>
            MatchesFinding(row, FindingFilter, index)), "FindingFilterCount");
        NotifyOptions(nameof(FindingsEmpty), nameof(FindingPrompt), nameof(CanClearFindingFilters));
    }

    private void FilterAdvice()
    {
        var selected = SelectedAdvice?.Group;
        var selectedRecord = SelectedRecord?.Record;
        Advice = adviceRows.Where(row => Visible(row) && (TopicFilter <= 0 || Topic(row) == TopicFilter)).ToArray();
        SelectedAdvice = Advice.FirstOrDefault(row => row.Group == selected) ?? Advice.FirstOrDefault();
        if (SelectedAdvice?.Group == selected && selectedRecord is not null)
            SelectedRecord = AffectedRecords.FirstOrDefault(row => row.Record == selectedRecord) ?? SelectedRecord;
        NotifyOptions(nameof(AdviceEmpty), nameof(AdvicePrompt), nameof(CanShowAllAdvice), nameof(CanSaveShownAdvice));
        ChecklistMarkdownCommand.NotifyCanExecuteChanged();
        ChecklistCsvCommand.NotifyCanExecuteChanged();
    }

    private void FilterPeople()
    {
        var selected = SelectedPerson?.Person;
        var term = Search.Trim();
        var matches = scoreRows.Where(row => term.Length == 0 ||
            Texts.Culture.CompareInfo.IndexOf(row.Name, term, System.Globalization.CompareOptions.IgnoreCase) >= 0 ||
            row.Xref.Contains(term, StringComparison.OrdinalIgnoreCase)).ToArray();
        People = matches.Where(row => MatchScore(row, ScoreFilter)).ToArray();
        SelectedPerson = People.FirstOrDefault(row => row.Person == selected) ?? People.FirstOrDefault();
        SetOptions(ScoreFilters, ScoreLabels, index => matches.Count(row => MatchScore(row, index)), "PeopleFilterCount");
        NotifyOptions(nameof(PeopleEmpty), nameof(PeoplePrompt), nameof(CanClearSearch), nameof(CanClearScoreFilter));
    }

    private void NotifyOptions(params string[] properties)
    {
        foreach (var property in properties)
            OnPropertyChanged(property);
    }

    private static FilterRow[] CreateOptions(int count) =>
        Enumerable.Range(0, count).Select(_ => new FilterRow()).ToArray();

    private void SetOptions(IReadOnlyList<FilterRow> options, string[] labels, Func<int, int>? count = null, string? countLabel = null)
    {
        for (var index = 0; index < options.Count; index++)
        {
            options[index].Label = Texts[labels[index]];
            var amount = HasAnalysis ? count?.Invoke(index) : null;
            options[index].Count = count is null ? "" : Number(amount);
            options[index].AccessibleLabel = amount is { } value && countLabel is not null
                ? Texts.Get(countLabel + (value == 1 ? "One" : ""), options[index].Label, options[index].Count)
                : options[index].Label;
        }
    }

    private void RefreshTopicCounts() => SetOptions(TopicFilters, AdviceLabels,
        index => adviceRows.Count(row => Visible(row) && (index == 0 || Topic(row) == index)), "AdviceFilterCount");

    private string Number(int? number) => analysis is null ? Texts["Unavailable"] : number?.ToString("N0", Texts.Culture) ?? "";
    private bool MatchesFinding(FindingRow row, int category, int severity) =>
        MatchCategory(row, category) && MatchSeverity(row, severity) &&
        (row.Finding.Category == Category.Syntax ? SyntaxEnabled : SemanticEnabled);

    private static bool MatchCategory(FindingRow row, int index) => index <= 0 || (int)row.Finding.Category == index - 1;
    private static bool MatchSeverity(FindingRow row, int index) => index <= 0 || (int)row.Finding.Severity == index - 1;
    private bool Visible(AdviceRow row) => row.Group.IsVisible((Strictness)Math.Max(0, StrictnessIndex));
    private static int Topic(AdviceRow row) => row.Rule switch
    {
        "RÅD-001" => 1, "RÅD-004" or "RÅD-005" => 3, "RÅD-006" or "RÅD-010" => 4, "RÅD-009" => 5, _ => 2
    };
    private static bool MatchScore(ScoreRow row, int index) => index switch
    {
        1 => row.Value < 50, 2 => row.Value is >= 50 and < 80, 3 => row.Value >= 80, 4 => row.Value is null, _ => true
    };

    private void SetStatus(string key, params object[] arguments)
    {
        if (key != "SaveCollision")
            retryExport = null;
        statusKey = key;
        statusArguments = arguments;
        NotifyOptions(nameof(StatusNote), nameof(IsProcessing), nameof(HasExportCollision));
        RetryExportCommand.NotifyCanExecuteChanged();
    }

    private void NotifyCommands()
    {
        RetryExportCommand.NotifyCanExecuteChanged();
        OpenCommand.NotifyCanExecuteChanged();
        RecheckCommand.NotifyCanExecuteChanged();
        ExportMarkdownCommand.NotifyCanExecuteChanged();
        ExportJsonCommand.NotifyCanExecuteChanged();
        ChecklistMarkdownCommand.NotifyCanExecuteChanged();
        ChecklistCsvCommand.NotifyCanExecuteChanged();
        SelectValidationCommand.NotifyCanExecuteChanged();
        SelectAdviceCommand.NotifyCanExecuteChanged();
        SelectCompletenessCommand.NotifyCanExecuteChanged();
        CopyReferenceCommand.NotifyCanExecuteChanged();
        CopyRecordsCommand.NotifyCanExecuteChanged();
    }

    partial void OnBusyChanged(bool value)
    {
        NotifyOptions(nameof(CanWork), nameof(CanSelectVersion), nameof(CanExportReport), nameof(CanSaveShownAdvice));
        NotifyCommands();
    }
    partial void OnActiveTabChanged(int value) => NotifyOptions(nameof(ShowValidation), nameof(ShowAdvice), nameof(ShowCompleteness));
    partial void OnVersionIndexChanged(int value)
    {
        if (value >= 0 && value < Versions.Count && path is not null && CanSelectVersion)
            _ = LoadAsync(path, (GedcomVersion)value);
    }

    partial void OnFindingFilterChanged(int value) => FilterFindings();
    partial void OnSeverityFilterChanged(int value) => FilterFindings();
    partial void OnSyntaxEnabledChanged(bool value) => FilterFindings();
    partial void OnSemanticEnabledChanged(bool value) => FilterFindings();
    partial void OnTopicFilterChanged(int value) => FilterAdvice();
    partial void OnStrictnessIndexChanged(int value)
    {
        FilterAdvice();
        RefreshTopicCounts();
    }
    partial void OnScoreFilterChanged(int value) => FilterPeople();
    partial void OnSearchChanged(string value) => FilterPeople();
    partial void OnSelectedFindingEntryChanged(FindingListItem? value)
    {
        ShowInFileCommand.NotifyCanExecuteChanged();
        CopyReferenceCommand.NotifyCanExecuteChanged();
    }
    partial void OnSelectedPersonChanged(ScoreRow? value) => OnPropertyChanged(nameof(HasPersonSelection));
    partial void OnSelectedAdviceChanged(AdviceRow? value)
    {
        OnPropertyChanged(nameof(HasAdviceSelection));
        CopyRecordsCommand.NotifyCanExecuteChanged();
        if (value is null)
        {
            Variants = [];
            SelectedVariant = null;
        }
        else
        {
            var group = value.Group;
            var chosen = choices.GetValueOrDefault(group, group.Recommended);
            Variants = group.Variants.Select(variant =>
                new VariantRow(variant, Texts.Variant(variant), Texts.Get("VariantCount", variant.Count, (double)variant.Count / group.Count),
                    100.0 * variant.Count / group.Count)).ToArray();
            SelectedVariant = Variants.First(row => row.Variant == chosen);
        }

        var oldRecord = SelectedRecord?.Record;
        AffectedRecords = value?.Group.Variants.SelectMany(variant => variant.Records
            .Select(record => new AffectedRow(record, Texts.Variant(variant), Texts))).ToArray() ?? [];
        SelectedRecord = AffectedRecords.FirstOrDefault(row => row.Record == oldRecord) ?? AffectedRecords.FirstOrDefault();
    }

    partial void OnSelectedVariantChanged(VariantRow? value)
    {
        if (SelectedAdvice is { } row && value is not null)
            choices[row.Group] = value.Variant;
        OnPropertyChanged(nameof(Recommendation));
    }
}
