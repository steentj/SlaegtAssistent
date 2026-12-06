using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SlaegtsAssistent.App.Services;
using SlaegtsAssistent.Core.Domain;
using SlaegtsAssistent.Core.FamilyTrees;
using SlaegtsAssistent.Core.Research;

namespace SlaegtsAssistent.App.ViewModels;

internal sealed record ResearchContext(string Workspace, FamilyTree Tree, FamilyTreeIndex Index, string PersonId);

public sealed partial class ResearchViewModel : ViewModelBase
{
    private static readonly string[] GoalInstructions =
    [
        "Vælg den opgave hvor et konkret opslag bedst kan identificere en ukendt forælder eller afklare modstrid om et forældreskab.",
        "Vælg den opgave hvor et konkret opslag bedst kan skelne mellem modstridende registreringer.",
        "Vælg den opgave hvor et konkret opslag bedst kan udfylde en ukendt livsdato.",
        "Vælg en opgave der kan give brugbare nye oplysninger med mindst mulig søgeindsats. Vælg den nærmeste generation, hvis opslagene ellers er lige konkrete.",
    ];

    private readonly Func<ResearchContext?> _getContext;
    private readonly Func<AppSettings> _getSettings;
    private readonly Action<string> _openPerson;
    private readonly ResearchLogStore _log = new();
    private readonly OllamaResearchClient _client;
    private ResearchContext? _lastContext;
    private ResearchSuggestion? _suggestion;

    internal ResearchViewModel(Func<ResearchContext?> getContext, Func<AppSettings> getSettings, Action<string> openPerson,
        OllamaResearchClient client)
    {
        _getContext = getContext;
        _getSettings = getSettings;
        _openPerson = openPerson;
        _client = client;
    }

    public IReadOnlyList<string> Goals { get; } =
        ["Find flere aner", "Afklar modstridende oplysninger", "Udfyld manglende livsdata", "Find noget med mindst mulig indsats"];

    public IReadOnlyList<string> Outcomes { get; } =
        Enum.GetValues<ResearchOutcome>().Select(OllamaResearchClient.OutcomeLabel).ToArray();

    [ObservableProperty] private bool includeAncestors = true;
    [ObservableProperty] private int goalIndex;
    [ObservableProperty] private string status = "";
    [ObservableProperty] private string target = "";
    [ObservableProperty] private string heading = "";
    [ObservableProperty] private string priorityReason = "";
    [ObservableProperty] private string sourceLabel = "";
    [ObservableProperty] private string nextStep = "";
    [ObservableProperty] private string check = "";
    [ObservableProperty] private string uncertainty = "";
    [ObservableProperty] private string evidence = "";
    [ObservableProperty] private bool hasSuggestion;
    [ObservableProperty] private bool hasSource;
    [ObservableProperty] private int outcomeIndex;
    [ObservableProperty] private string place = "";
    [ObservableProperty] private string fromYear = "";
    [ObservableProperty] private string toYear = "";
    [ObservableProperty] private string reference = "";
    [ObservableProperty] private IReadOnlyList<string> history = [];

    partial void OnGoalIndexChanged(int value) => InvalidateSuggestion();
    partial void OnIncludeAncestorsChanged(bool value) => InvalidateSuggestion();

    internal void RefreshContext()
    {
        var current = _getContext();
        if (current == _lastContext) return;
        var workspaceChanged = current?.Workspace != _lastContext?.Workspace;
        _lastContext = current;
        Target = current is null ? "Vælg en person fra det importerede slægtstræ i personlisten eller under Graf."
            : $"Udgangspunkt: {current.Index.Find(current.PersonId)?.Name}";
        InvalidateSuggestion();
        if (!workspaceChanged) return;
        History = [];
        if (current is null) return;
        try { PublishHistory(current, _log.Read(current.Workspace)); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        { Status = $"Forskningsloggen kunne ikke læses: {exception.Message}"; }
    }

    internal void InvalidateSuggestion()
    {
        SuggestCancelCommand.Execute(null);
        Status = "";
        _suggestion = null;
        HasSuggestion = false;
        HasSource = false;
        OpenPersonCommand.NotifyCanExecuteChanged();
        RecordAttemptCommand.NotifyCanExecuteChanged();
        SuggestCommand.NotifyCanExecuteChanged();
    }

    private bool CanSuggest() => _getContext() is not null;

    [RelayCommand(CanExecute = nameof(CanSuggest), IncludeCancelCommand = true)]
    private async Task SuggestAsync(CancellationToken token)
    {
        var context = _getContext();
        if (context is null || context != _lastContext || GoalIndex < 0 || GoalIndex >= Goals.Count || token.IsCancellationRequested) return;
        var goal = GoalIndex;
        var includeAncestors = IncludeAncestors;
        var settings = _getSettings();
        _suggestion = null;
        HasSuggestion = false;
        HasSource = false;
        OpenPersonCommand.NotifyCanExecuteChanged();
        RecordAttemptCommand.NotifyCanExecuteChanged();
        Status = "Finder forskningsopgaver…";

        try
        {
            var attempts = await Task.Run(() => _log.Read(context.Workspace), token);
            var researchGoal = (ResearchGoal)goal;
            var tasks = await Task.Run(() => ResearchPlanner.CreateTasks(context.Tree, context.Index, context.PersonId,
                includeAncestors, researchGoal, attempts, token), token);
            token.ThrowIfCancellationRequested();
            if (_getContext() != context) return;
            PublishHistory(context, attempts);
            if (tasks.Count == 0)
            {
                Status = "Der er ingen forskningsopgaver for det valgte område.";
                return;
            }

            var suggestion = new ResearchSuggestion(tasks[0], tasks[0].Sources.FirstOrDefault(), null);
            var status = "Forslag fra registreringerne og forskningsloggen.";
            if (!string.IsNullOrWhiteSpace(settings.ResearchLanguageModel))
            {
                Status = "Ollama udarbejder næste forskningsopslag…";
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                    timeout.CancelAfter(TimeSpan.FromMinutes(2));
                    var candidates = ResearchPlanner.SelectCandidates(tasks, researchGoal);
                    var result = await _client.SuggestAsync(candidates, GoalInstructions[goal], settings.ResearchLanguageModel,
                        settings.UseResearchDecisionModel ? settings.ResearchDecisionModel ?? "" : null, attempts, timeout.Token,
                        requireConcreteSource: researchGoal == ResearchGoal.Ancestors && suggestion.Task.ConcernsParentage &&
                            suggestion.Task.HasConcreteSource);
                    if (result is null)
                    {
                        if (_getContext() != context || token.IsCancellationRequested) return;
                        if (researchGoal != ResearchGoal.Ancestors || !suggestion.Task.ConcernsParentage)
                        {
                            Status = "Beslutningsmodellen vurderer, at oplysningerne er utilstrækkelige. Kontrollér først sted, periode og de kendte kilder.";
                            return;
                        }
                        status = "Beslutningsmodellen fandt ikke et oplagt opslag. Viser den prioriterede aneopgave og første afklaring.";
                    }
                    else
                    {
                        suggestion = result;
                        var modelStatus = settings.UseResearchDecisionModel ? "Lokale modeller" : "C#-prioritering med lokal vejledning";
                        status = $"{modelStatus}. Gennemgå vejledningen før opslag.";
                    }
                }
                catch (Exception exception) when (!token.IsCancellationRequested &&
                    exception is HttpRequestException or IOException or InvalidDataException or JsonException or KeyNotFoundException or
                    InvalidOperationException or FormatException or OperationCanceledException)
                {
                    status = exception is InvalidDataException
                        ? $"Viser C#-forslaget. {exception.Message}"
                        : "Ollama kunne ikke færdiggøre vejledningen. Viser C#-forslaget.";
                }
            }

            token.ThrowIfCancellationRequested();
            if (_getContext() != context) return;
            PublishSuggestion(suggestion, researchGoal, tasks);
            Status = status;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            if (_getContext() == context && Status.EndsWith('…')) Status = "Forskningsforslaget blev afbrudt.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if (_getContext() == context && !token.IsCancellationRequested)
                Status = $"Forskningsloggen kunne ikke læses: {exception.Message}";
        }
    }

    private void PublishSuggestion(ResearchSuggestion suggestion, ResearchGoal goal, IReadOnlyList<ResearchTask> rankedTasks)
    {
        _suggestion = suggestion;
        var task = suggestion.Task;
        var source = suggestion.Source;
        Heading = $"{task.PersonName} · {task.Question}";
        PriorityReason = goal == ResearchGoal.Ancestors && task.ConcernsParentage
            ? ExplainPriority(task, rankedTasks)
            : "";
        Evidence = string.Join(Environment.NewLine, task.Evidence);
        SourceLabel = source is null ? "Ingen kildekandidat valgt" : $"{source.Description} · Dækning skal kontrolleres";
        NextStep = source switch
        {
            _ when task.ConcernsParentage && task.HadConcreteSource && !task.HasConcreteSource =>
                "Se de tidligere opslag i forskningsloggen, og undersøg en alternativ kilde.",
            null => "Kontrollér personens sted, periode og de allerede registrerede kilder.",
            { Place: null } => "Afklar først personens sogn eller bopæl.",
            { Years: null } => "Afklar først, hvilken periode opslaget skal dække.",
            _ => $"Kontrollér kildedækningen for {source.Place}, {source.Years}. Søg derefter efter {task.PersonName}.",
        };
        Check = source is null ? "" : $"{source.Check} Sammenhold flere oplysninger for at skelne mellem navnebrødre.";
        Uncertainty = suggestion.Guidance is { } guidance
            ? $"Modellens vejledning: {guidance.FirstStep}\n{guidance.Verify}\nUsikkerhed: {guidance.Uncertainty}" : "";
        OutcomeIndex = 0;
        Place = source?.Place ?? "";
        FromYear = source?.Years?.From.ToString(CultureInfo.InvariantCulture) ?? "";
        ToYear = source?.Years?.To.ToString(CultureInfo.InvariantCulture) ?? "";
        Reference = "";
        HasSource = source is not null;
        HasSuggestion = true;
        OpenPersonCommand.NotifyCanExecuteChanged();
        RecordAttemptCommand.NotifyCanExecuteChanged();
    }

    private static string ExplainPriority(ResearchTask task, IReadOnlyList<ResearchTask> rankedTasks)
    {
        var target = task.Generation switch
        {
            1 => "en forælder til udgangspunktet",
            2 => "en bedsteforælder til udgangspunktet",
            3 => "en oldeforælder til udgangspunktet",
            4 => "en tipoldeforælder til udgangspunktet",
            _ => $"en ane {task.Generation} generationer fra udgangspunktet",
        };
        var reason = $"Prioriteret for at afklare {target}.";
        var blocked = rankedTasks.Where(candidate => candidate.ConcernsParentage &&
                candidate.Generation < task.Generation && !candidate.HasConcreteSource)
            .MinBy(candidate => (candidate.Generation, !candidate.HadConcreteSource));
        if (blocked is null) return reason;

        var obstacle = blocked.HadConcreteSource
            ? "de afgrænsede opslag er udtømte ifølge forskningsloggen"
            : "der mangler sted eller periode for et afgrænset opslag";
        return $"{reason} Opgaven om forældrene til {blocked.PersonName} må vente, fordi {obstacle}.";
    }

    private bool CanOpenPerson() => _suggestion is not null;

    [RelayCommand(CanExecute = nameof(CanOpenPerson))]
    private void OpenPerson()
    {
        if (_suggestion is { } suggestion && _getContext() == _lastContext)
            _openPerson(suggestion.Task.PersonId);
    }

    private bool CanRecordAttempt() => _suggestion?.Source is not null;

    [RelayCommand(CanExecute = nameof(CanRecordAttempt))]
    private void RecordAttempt()
    {
        if (_suggestion is not { Source: { } source } suggestion || _getContext() is not { } context ||
            context != _lastContext || OutcomeIndex < 0 || OutcomeIndex >= Outcomes.Count) return;
        var outcome = (ResearchOutcome)OutcomeIndex;
        ResearchYears? years = null;
        if (int.TryParse(FromYear, out var from) && int.TryParse(ToYear, out var to) && from >= 1 && to <= 9999 && from <= to)
            years = new ResearchYears(from, to);
        if ((outcome != ResearchOutcome.Planned && (years is null || string.IsNullOrWhiteSpace(Place))) ||
            (years is null && (!string.IsNullOrWhiteSpace(FromYear) || !string.IsNullOrWhiteSpace(ToYear))))
        {
            Status = "Angiv sted og en gyldig periode for det afsluttede opslag.";
            return;
        }
        if (outcome == ResearchOutcome.Lost && string.IsNullOrWhiteSpace(Reference))
        {
            Status = "Angiv, hvor det er dokumenteret, at kilden er gået tabt.";
            return;
        }

        try
        {
            var entry = new ResearchAttempt(suggestion.Task.PersonId, source with { Place = Optional(Place), Years = years },
                outcome, Optional(Reference), DateTimeOffset.UtcNow);
            PublishHistory(context, _log.Append(context.Workspace, entry));
            Status = "Forskningsloggen er gemt.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Status = $"Forskningsloggen kunne ikke gemmes: {exception.Message}";
        }
    }

    private void PublishHistory(ResearchContext context, IReadOnlyList<ResearchAttempt> attempts) =>
        History = attempts.Reverse().Select(attempt =>
            $"{context.Index.Find(attempt.PersonId)?.Name ?? attempt.PersonId} · {attempt.Source.Description} · " +
            $"{OllamaResearchClient.OutcomeLabel(attempt.Outcome)}{(attempt.Reference is null ? "" : $" · {attempt.Reference}")}")
            .ToArray();

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
