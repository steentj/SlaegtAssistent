using CommunityToolkit.Mvvm.ComponentModel;
using GedcomChecker.Core;

namespace GedcomChecker.App.ViewModels;

public sealed record Metric(string Label, string Value, string Tone = "neutral");
public sealed partial class FilterRow : ObservableObject
{
    [ObservableProperty] private string label = "";
    [ObservableProperty] private string count = "";
}
public sealed record FindingRow(Finding Finding, Texts Texts)
{
    public string Severity => Texts[Finding.Severity.ToString()];
    public string Category => Texts[Finding.Category.ToString()];
    public string Rule => Finding.RuleId;
    public string Tone => Finding.Severity.ToString().ToLowerInvariant();
    public string Line => Finding.Line?.ToString(Texts.Culture) ?? Texts["Unavailable"];
    public string Xref => Finding.RecordXref ?? Texts["Unavailable"];
    public string Message => Texts.Message(Finding);
    public string Guidance => Texts[Finding.Guidance];
    public string? StandardReference { get; } = Texts.StandardReference(Finding);
    public bool HasStandardReference => StandardReference is not null;
    public IReadOnlyList<ContextLine> Context => Finding.ContextLines;
    public bool HasLine => Finding.Line is not null;
}

public sealed partial class FindingListItem(
    FindingRow row, IReadOnlyList<FindingRow>? occurrences = null, bool isOccurrence = false) : ObservableObject
{
    public FindingRow Row { get; } = row;
    internal IReadOnlyList<FindingRow> Occurrences { get; } = occurrences ?? [];
    public bool IsGroup => Occurrences.Count > 1;
    public bool IsOccurrence { get; } = isOccurrence;
    public string Line => IsGroup ? "" : Row.Line;
    public string Xref => IsGroup ? "" : Row.Xref;
    public string Message => IsOccurrence
        ? Row.Context.FirstOrDefault(line => line.IsSelected)?.Text ?? Row.Message
        : Row.Message;
    public string CountLabel => Row.Texts.Get("FindingGroupCount", Occurrences.Count);
    public string AccessibleLabel => IsGroup
        ? Row.Texts.Get("FindingGroupLabel", Row.Message, CountLabel)
        : Row.Texts.Get("FindingEntryLabel", Message, Line, Xref);
    public string DisclosureLabel => Row.Texts.Get(IsExpanded ? "CollapseFindingGroup" : "ExpandFindingGroup",
        Occurrences.Count, Row.Message);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisclosureLabel))]
    private bool isExpanded;

    internal IEnumerable<FindingListItem> CreateChildren() =>
        Occurrences.Select(occurrence => new FindingListItem(occurrence, isOccurrence: true));
}

public sealed record AffectedRow(AffectedRecord Record, string Label, Texts Texts)
{
    public string Name => Record.Name.Length > 0 ? Record.Name : Texts["Unnamed"];
    public string Xref => Record.Xref ?? Texts["Unavailable"];
    public string Location => Label + " · " + Texts.Get("LineNumber", Record.Line);
    public string Example => Record.Example;
}
public sealed record VariantRow(AdvisorVariant Variant, string Label, string Count, double Percent);
public sealed record AdviceRow(AdvisorGroup Group, Texts Texts)
{
    public string Rule => Group.Finding.RuleId;
    public string Message => Texts.Message(Group.Finding);
    public string Guidance => Texts[Group.Finding.Guidance];
    public string Count => Texts.Get("ObservationCount", Group.RecordCount);
    public string Summary => string.Join(" · ", Group.Variants.Where(variant => variant.Count > 0).Take(3).Select(Texts.Variant));
    public double Share => 100.0 * Group.Variants[0].Count / Group.Count;
}

public sealed record ScoreRow(PersonScore Person, int? Value, IReadOnlySet<ScoreCategory> Enabled, Texts Texts)
{
    public string Name => Person.Name.Length > 0 ? Person.Name : Texts["Unnamed"];
    public string Xref => Person.Xref ?? Texts["Unavailable"];
    public string Life => Person.BirthYear is null && Person.DeathYear is null ? Texts["Unavailable"] :
        $"{Person.BirthYear?.ToString() ?? "?"}–{Person.DeathYear?.ToString() ?? "?"}";
    public int Progress => Value ?? 0;
    public string Score => Value is { } value ? Texts.Get("ScoreLabel", value) : Texts["Unavailable"];
    public string Detail => Value is { } value ? Texts.Get("CompleteLabel", value) : Texts["NoScore"];
    public string Missing
    {
        get
        {
            if (Value is null)
                return Texts["Unavailable"];
            var missing = Person.Parts.Where(part => Enabled.Contains(part.Category) && part.Status != ScoreStatus.Complete)
                .Select(part => Texts[part.Category.ToString()]).ToArray();
            return missing.Length == 0 ? Texts["EmptyMissing"] : string.Join(", ", missing);
        }
    }
    public IEnumerable<ScorePartRow> Parts => Person.Parts.Where(part => Enabled.Contains(part.Category))
        .Select(part => new ScorePartRow(Texts[part.Category.ToString()], Texts[part.Status.ToString()],
            part.Status.ToString().ToLowerInvariant(), part.MissingFieldKeys is { Count: > 0 } missing
                ? Texts.Get("MissingItems", string.Join(", ", missing.Select(key => Texts[key])))
                : Texts.Get(part.Category + ".Help", part.Detail ?? "")));
}

public sealed record ScorePartRow(string Label, string Status, string Tone, string Explanation);

public sealed partial class ScoreToggle(ScoreCategory category, Action changed) : ObservableObject
{
    public ScoreCategory Category { get; } = category;
    [ObservableProperty] private bool enabled = true;
    [ObservableProperty] private string label = "";
    partial void OnEnabledChanged(bool value) => changed();
}
