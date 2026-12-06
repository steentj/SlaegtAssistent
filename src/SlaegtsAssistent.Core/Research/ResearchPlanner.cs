using System.Globalization;
using System.Text.RegularExpressions;
using SlaegtsAssistent.Core.Domain;
using SlaegtsAssistent.Core.FamilyTrees;

namespace SlaegtsAssistent.Core.Research;

public enum ResearchGoal { Ancestors, Conflicts, LifeDates, Quick }
public enum ResearchTaskKind { Parents, Conflict, Birth, Death }
public enum ResearchSourceKind { Baptism, Census, Marriage, Burial }
public enum ResearchOutcome { Planned, Found, NoResult, Unavailable, Lost }

public sealed record ResearchYears(int From, int To)
{
    public override string ToString() => From == To ? $"{From}" : $"{From}–{To}";

    public bool Overlaps(ResearchYears other) => From <= other.To && other.From <= To;

    public ResearchYears Shift(int from, int to) => new(Math.Max(1, From + from), Math.Min(9999, To + to));
}

public sealed record ResearchSource(ResearchSourceKind Kind, string? Place, ResearchYears? Years)
{
    public string Name => Kind switch
    {
        ResearchSourceKind.Baptism => "Kirkebog – dåb",
        ResearchSourceKind.Census => "Folketælling",
        ResearchSourceKind.Marriage => "Kirkebog – vielse",
        _ => "Kirkebog – begravelse",
    };

    public string Description => $"{Name} · {Place ?? "Ukendt sted"} · {Years?.ToString() ?? "Ukendt periode"}";

    public string Check => Kind switch
    {
        ResearchSourceKind.Baptism => "Kontrollér barnets navn, dato og de angivne forældre.",
        ResearchSourceKind.Census => "Kontrollér navn, alder, husstand og eventuelle angivne relationer.",
        ResearchSourceKind.Marriage => "Kontrollér brudeparrets identitet og eventuelle oplysninger om forældre.",
        _ => "Kontrollér navn, alder, bopæl, dødsdato og begravelsesdato.",
    };
}

public sealed record ResearchAttempt(string PersonId, ResearchSource Source, ResearchOutcome Outcome,
    string? Reference, DateTimeOffset RecordedAt);

public sealed record ResearchTask(string PersonId, string PersonName, ResearchTaskKind Kind, string Question,
    IReadOnlyList<string> Evidence, IReadOnlyList<ResearchSource> Sources)
{
    public int Generation { get; init; }
    public bool IsParentageConflict { get; init; }
    public bool HadConcreteSource { get; init; }
    public bool ConcernsParentage => Kind == ResearchTaskKind.Parents || IsParentageConflict;
    public bool HasConcreteSource => Sources.Any(source => source is { Place: not null, Years: not null });
}

public static partial class ResearchPlanner
{
    public static IReadOnlyList<ResearchTask> CreateTasks(FamilyTree tree, FamilyTreeIndex index, string rootId,
        bool includeAncestors, ResearchGoal goal, IReadOnlyList<ResearchAttempt> attempts,
        CancellationToken cancellationToken = default)
    {
        var tasks = new List<ResearchTask>();
        var pending = new Queue<(string Id, int Generation)>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        pending.Enqueue((rootId, 0));
        while (pending.TryDequeue(out var entry))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (id, generation) = entry;
            if (!visited.Add(id) || tree.FindPerson(id) is not { } person) continue;
            var parents = index.Parents(id);
            AddTasks(tree, person, generation, parents, attempts, tasks);
            if (!includeAncestors) continue;
            if (parents.Father is { } father) pending.Enqueue((father.Id, generation + 1));
            if (parents.Mother is { } mother) pending.Enqueue((mother.Id, generation + 1));
        }

        return tasks.OrderBy(task => Priority(task, goal))
            .ThenBy(task => goal == ResearchGoal.Ancestors && task.ConcernsParentage ? task.Generation : 0)
            .ThenByDescending(task => task.HasConcreteSource)
            .ThenByDescending(task => task.Sources.Count > 0)
            .ThenBy(task => goal == ResearchGoal.Quick ? task.Generation : 0)
            .ThenBy(task => task.PersonId, StringComparer.Ordinal)
            .ThenBy(task => task.Kind)
            .ToArray();
    }

    public static IReadOnlyList<ResearchTask> SelectCandidates(IReadOnlyList<ResearchTask> rankedTasks, ResearchGoal goal)
    {
        if (goal != ResearchGoal.Ancestors || rankedTasks.FirstOrDefault() is not { ConcernsParentage: true } first)
            return rankedTasks;

        return rankedTasks.Where(task => task.ConcernsParentage && task.Generation == first.Generation &&
            task.HasConcreteSource == first.HasConcreteSource).ToArray();
    }

    private static int Priority(ResearchTask task, ResearchGoal goal) => goal switch
    {
        ResearchGoal.Ancestors when task.ConcernsParentage => task.HasConcreteSource ? 0 : 1,
        ResearchGoal.Ancestors => 2,
        ResearchGoal.Conflicts when task.Kind == ResearchTaskKind.Conflict => 0,
        ResearchGoal.LifeDates when task.Kind is ResearchTaskKind.Birth or ResearchTaskKind.Death => 0,
        ResearchGoal.Quick when task.HasConcreteSource => 0,
        _ => 1,
    };

    private static void AddTasks(FamilyTree tree, Person person, int generation, FamilyTreeParents parents, IReadOnlyList<ResearchAttempt> attempts,
        List<ResearchTask> tasks)
    {
        var name = FamilyTreeIndex.FormatName(person);
        var birth = ParseYears(person.BirthDate);
        var death = ParseYears(person.DeathDate);
        var birthPlace = Clean(person.BirthPlace);
        var deathPlace = Clean(person.DeathPlace);
        var evidence = new List<string>
        {
            $"GEDCOM · fødsel: {Clean(person.BirthDate) ?? "ukendt"}, {birthPlace ?? "ukendt sted"}",
            $"GEDCOM · død: {Clean(person.DeathDate) ?? "ukendt"}, {deathPlace ?? "ukendt sted"}",
        };
        ResearchSource Baptism(ResearchYears? years) => new(ResearchSourceKind.Baptism, birthPlace, years);
        ResearchSource Census() => new(ResearchSourceKind.Census, birthPlace, birth?.Shift(0, 15));
        ResearchSource Burial(ResearchYears? years) => new(ResearchSourceKind.Burial, deathPlace, years);

        void Add(ResearchTaskKind kind, string question, IReadOnlyList<ResearchSource> sources,
            bool isParentageConflict = false, params string[] findings)
        {
            var candidates = sources.SelectMany(source => ApplyHistory(person.RecordId, source, attempts))
                .OrderByDescending(source => source is { Place: not null, Years: not null })
                .ToArray();
            tasks.Add(new ResearchTask(person.RecordId, name, kind, question, [.. evidence, .. findings], candidates)
            {
                Generation = kind == ResearchTaskKind.Parents || isParentageConflict ? generation + 1 : generation,
                IsParentageConflict = isParentageConflict,
                HadConcreteSource = sources.Any(source => source is { Place: not null, Years: not null }),
            });
        }

        foreach (var source in person.Events.Where(item => item.Tag is "BIRT" or "DEAT")
                     .SelectMany(item => item.Sources.Select(source => (item.Tag, Source: source)))
                     .Select(item => $"GEDCOM-kildehenvisning ({(item.Tag == "BIRT" ? "fødsel" : "død")}) · {Clean(item.Source.Title) ?? Clean(item.Source.RecordId) ?? "Ukendt titel"} {Clean(item.Source.Page)}".TrimEnd())
                     .Distinct().Take(8))
            evidence.Add(source);

        if (parents.Father is null || parents.Mother is null)
        {
            var relationship = parents.HasCandidates ? "Forældrerelationen er uafklaret i GEDCOM."
                : "Der er ingen kendte forældre i det importerede træ.";
            var marriage = person.FamilyEvents.FirstOrDefault(item => item.Tag == "MARR");
            ResearchSource[] sources =
                [Baptism(birth?.Shift(0, 2)), Census(), new(ResearchSourceKind.Marriage, Clean(marriage?.Place), ParseYears(marriage?.Date))];
            Add(ResearchTaskKind.Parents, "Hvem var personens biologiske forældre?", sources, findings: [relationship]);

            var birthFamilies = person.ChildhoodFamilyLinks
                .Where(link => string.Equals(link.Pedigree, "birth", StringComparison.OrdinalIgnoreCase) && link.AdoptedBy is null)
                .Select(link => tree.FindFamily(link.FamilyId)).OfType<Family>().ToArray();
            AddParentConflict("far", birthFamilies.Select(family => family.Husband), sources);
            AddParentConflict("mor", birthFamilies.Select(family => family.Wife), sources);
        }

        void AddParentConflict(string role, IEnumerable<Person?> candidates, ResearchSource[] sources)
        {
            var distinct = candidates.OfType<Person>().DistinctBy(parent => parent.RecordId).ToArray();
            if (distinct.Length < 2) return;
            Add(ResearchTaskKind.Conflict, $"Hvilken registrering af personens biologiske {role} understøttes af kilderne?",
                sources, isParentageConflict: true, findings: distinct.Take(8).Select(parent =>
                    $"GEDCOM · angivet som biologisk {role}: {FamilyTreeIndex.FormatName(parent)} ({parent.RecordId})").ToArray());
        }

        if (Clean(person.BirthDate) is null)
        {
            var baptism = person.Events.FirstOrDefault(item => item.Tag is "CHR" or "BAPM");
            Add(ResearchTaskKind.Birth, "Hvornår blev personen født?",
                [new(ResearchSourceKind.Baptism, birthPlace ?? Clean(baptism?.Place), ParseYears(baptism?.Date)), Census()]);
        }
        if (Clean(person.DeathDate) is null)
        {
            var burial = person.Events.FirstOrDefault(item => item.Tag == "BURI");
            Add(ResearchTaskKind.Death, "Hvornår døde personen?",
                [new(ResearchSourceKind.Burial, deathPlace ?? Clean(burial?.Place), ParseYears(burial?.Date))]);
        }

        foreach (var tag in new[] { "BIRT", "DEAT" })
        {
            var dates = person.Events.Where(item => item.Tag == tag)
                .Select(item => (Date: item.Date, Years: ParseYears(item.Date)))
                .Where(item => item.Years is not null).ToArray();
            if (!dates.Any(first => dates.Any(second => !first.Years!.Overlaps(second.Years!)))) continue;
            var period = new ResearchYears(dates.Min(item => item.Years!.From), dates.Max(item => item.Years!.To));
            var isBirth = tag == "BIRT";
            var findings = dates.Select(item => $"GEDCOM · modstridende {(isBirth ? "fødselsdato" : "dødsdato")}: {item.Date}")
                .Distinct().Take(8).ToArray();
            Add(ResearchTaskKind.Conflict, isBirth ? "Hvilken fødselsdato understøttes af kilderne?" : "Hvilken dødsdato understøttes af kilderne?",
                [isBirth ? Baptism(period.Shift(0, 2)) : Burial(period.Shift(0, 1))], findings: findings);
        }
    }

    private static IEnumerable<ResearchSource> ApplyHistory(string personId, ResearchSource source, IReadOnlyList<ResearchAttempt> attempts)
    {
        if (source is not { Place: { } place, Years: { } years }) return [source];

        var remaining = new List<ResearchYears> { years };
        foreach (var attempt in attempts)
        {
            if (attempt.Source.Kind != source.Kind || attempt.Source.Years is not { } excluded ||
                !string.Equals(place, attempt.Source.Place, StringComparison.OrdinalIgnoreCase) ||
                !(attempt.Outcome == ResearchOutcome.Lost ||
                  (attempt.PersonId == personId && attempt.Outcome is ResearchOutcome.NoResult or ResearchOutcome.Found)))
                continue;

            var next = new List<ResearchYears>();
            foreach (var range in remaining)
            {
                if (!range.Overlaps(excluded)) next.Add(range);
                else
                {
                    if (range.From < excluded.From) next.Add(new ResearchYears(range.From, excluded.From - 1));
                    if (range.To > excluded.To) next.Add(new ResearchYears(excluded.To + 1, range.To));
                }
            }
            remaining = next;
        }
        return remaining.Select(range => source with { Years = range });
    }

    internal static ResearchYears? ParseYears(string? date)
    {
        if (Clean(date) is not { } text) return null;
        text = text.ToUpperInvariant();
        var range = RangePattern().Match(text);
        if (!range.Success) return ParseYear(text);

        var from = ParseYear(range.Groups[1].Success ? range.Groups[1].Value : range.Groups[3].Value);
        var to = ParseYear(range.Groups[2].Success ? range.Groups[2].Value : range.Groups[4].Value);
        return from is not null && to is not null && from.From <= to.To ? new ResearchYears(from.From, to.To) : null;
    }

    private static ResearchYears? ParseYear(string text)
    {
        var exact = DatePattern().Match(text);
        if (!exact.Success || !int.TryParse(exact.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || year == 0) return null;
        var years = new ResearchYears(year, year);
        return exact.Groups[1].Success ? years.Shift(-2, 2) : years;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex(@"^(?:(ABT|CAL|EST)\s+)?(?:(?:\d{1,2}\s+)?(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC)\s+)?([0-9]{1,4})$")]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"^(?:BET (.+) AND (.+)|FROM (.+) TO (.+))$")]
    private static partial Regex RangePattern();
}
