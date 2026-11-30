namespace GedcomChecker.Core;

public enum GedcomVersion { V551, V55, V70 }
public enum Category { Syntax, Semantic, Advisor }
public enum Severity { Error, Warning, Tip }
public enum Strictness { Mild, Normal, Pedantic }
public enum ScoreCategory { Identity, Birth, Death, Parents, Family, Sources, Census, Media, Probate, Military }
public enum ScoreStatus { Complete, Partial, Missing }
public enum ExportFormat { Markdown, Json, Csv }

public sealed record Finding(
    string RuleId, Category Category, Severity Severity, int? Line, string? RecordXref,
    string MessageKey, IReadOnlyList<object> MessageArgs, string Guidance)
{
    internal GedcomDocument? Document { get; init; }
    internal StandardReference? StandardReference { get; init; }
    public IReadOnlyList<ContextLine> ContextLines => Line is int number
        ? Document?.Context(number) ?? []
        : [];
}

public sealed record ContextLine(int Number, string Text, bool IsSelected);
public sealed record AffectedRecord(string? Xref, string Name, int Line, int RecordLine, string Example);
public sealed record AdvisorVariant(string LabelKey, string? Detail, IReadOnlyList<AffectedRecord> Records)
{
    public int Count => Records.Count;
}
public sealed record AdvisorGroup(Finding Finding, IReadOnlyList<AdvisorVariant> Variants)
{
    public int Count { get; } = Variants.Sum(variant => variant.Count);
    public int RecordCount { get; } = Variants.SelectMany(variant => variant.Records)
        .Select(record => record.RecordLine).Distinct().Count();
    public AdvisorVariant Recommended => Finding.RuleId == "RÅD-007" && Variants[^1].Count == 0
        ? Variants[^1] : Variants[0];
    public bool IsVisible(Strictness strictness) => RecordCount > (strictness switch
    {
        Strictness.Mild => 20, Strictness.Normal => 5, _ => 0
    });
}

public sealed record ScorePart(ScoreCategory Category, int Weight, double Fraction, string? Detail = null,
    IReadOnlyList<string>? MissingFieldKeys = null)
{
    public ScoreStatus Status => Fraction switch
    {
        >= 1 => ScoreStatus.Complete, > 0 => ScoreStatus.Partial, _ => ScoreStatus.Missing
    };
}

public sealed record PersonScore(string? Xref, string Name, int Line, int? BirthYear, int? DeathYear,
    IReadOnlyList<ScorePart> Parts, bool HasSources, bool HasMedia)
{
    public int? Calculate(IReadOnlySet<ScoreCategory> enabled)
    {
        double points = 0;
        var weight = 0;
        foreach (var part in Parts)
        {
            if (!enabled.Contains(part.Category))
                continue;
            points += part.Weight * part.Fraction;
            weight += part.Weight;
        }
        return weight == 0 ? null : (int)Math.Round(100 * points / weight, MidpointRounding.AwayFromZero);
    }
}

public sealed record Analysis(GedcomDocument Document, GedcomVersion Version, int PersonCount, int FamilyCount,
    IReadOnlyList<Finding> Findings, IReadOnlyList<AdvisorGroup> Advice, IReadOnlyList<PersonScore> People);

public sealed class GedcomDocument
{
    internal GedcomDocument(string[] lines, string encoding)
    {
        Lines = lines;
        Encoding = encoding;
    }

    public IReadOnlyList<string> Lines { get; }
    public string Encoding { get; }
    public string? DeclaredVersion { get; internal set; }

    public IReadOnlyList<ContextLine> Context(int line, int radius = 3)
    {
        var first = Math.Max(1, line - radius);
        var last = Math.Min(Lines.Count, line + radius);
        var result = new List<ContextLine>();
        for (var number = first; number <= last; number++)
            result.Add(new ContextLine(number, Lines[number - 1], number == line));
        return result;
    }
}

internal sealed class Node(int number, int level, string tag, string? xref, string value, Node? parent)
{
    private List<Node>? children;
    internal int Number { get; } = number;
    internal int Level { get; } = level;
    internal string Tag { get; } = tag;
    internal string? Xref { get; } = xref;
    internal string Value { get; } = value;
    internal Node? Parent { get; } = parent;
    internal Node? Root { get; } = parent?.Record;
    internal Node Record => Root ?? this;
    internal string? Pointer => Parser.IsPointer(Value) ? Value : null;
    internal IReadOnlyList<Node> Children => children ?? (IReadOnlyList<Node>)[];
    internal void Add(Node child) => (children ??= []).Add(child);
    internal Node? Child(string name)
    {
        if (children is not null)
            foreach (var child in children)
                if (child.Tag == name)
                    return child;
        return null;
    }
    internal IEnumerable<Node> WithTag(string name) => Children.Where(child => child.Tag == name);
    internal string? Data(string name) => Child(name)?.Value;
}

internal sealed class Dataset(GedcomDocument document, GedcomVersion version)
{
    internal GedcomDocument Document { get; } = document;
    internal GedcomVersion Version { get; } = version;
    internal List<Node> Nodes { get; } = [];
    internal List<Node> Roots { get; } = [];
    internal Dictionary<string, Node> References { get; } = new(StringComparer.Ordinal);
    internal List<Finding> Findings { get; } = [];

    internal Finding Create(string id, Severity severity, int? line, string? xref, string suffix,
        params object[] args) => Create(id, severity, line, xref, suffix, args, null);

    private Finding Create(string id, Severity severity, int? line, string? xref, string suffix,
        object[] args, Node? node)
    {
        var category = id.StartsWith("SYN", StringComparison.Ordinal) ? Category.Syntax
            : id.StartsWith("SEM", StringComparison.Ordinal) ? Category.Semantic : Category.Advisor;
        return new Finding(id, category, severity, line, xref, id + suffix, args, id + ".Guidance")
        {
            Document = Document,
            StandardReference = StandardReferences.For(Version, id + suffix, node)
        };
    }

    internal void Add(string id, Severity severity, Node? node, string suffix = "", params object[] args) =>
        Findings.Add(Create(id, severity, node?.Number, node?.Record.Xref, suffix, args, node));
}
