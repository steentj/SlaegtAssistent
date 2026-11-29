namespace GedcomChecker.Core;

internal static class Completeness
{
    private static readonly int[] DanishCensuses =
        [1787, 1801, 1834, 1840, 1845, 1850, 1855, 1860, 1870, 1880, 1890, 1901, 1906, 1911, 1916, 1921, 1925, 1930, 1940];

    private static readonly HashSet<string> Administrative =
        ["ALIA", "ANCI", "ASSO", "CHAN", "CREA", "DESI", "EXID", "FAMC", "FAMS", "UID", "RIN", "AFN", "RFN",
            "REFN", "NOTE", "SNOTE", "OBJE", "SOUR", "RESN", "SUBM"];

    internal static PersonScore Score(Genealogy.Person person, Dataset data, int year)
    {
        var record = person.Record;
        var parts = new List<ScorePart>(10);
        var name = person.Name;
        var nameValue = name?.Value ?? "";
        var firstSlash = nameValue.IndexOf('/');
        var secondSlash = firstSlash >= 0 ? nameValue.IndexOf('/', firstSlash + 1) : -1;
        var given = Evidence.HasText(name?.Child("GIVN")) ||
            (firstSlash < 0 ? nameValue.Trim().Length > 0 : nameValue.AsSpan(0, firstSlash).Trim().Length > 0);
        var surname = Evidence.HasText(name?.Child("SURN")) ||
            secondSlash > firstSlash + 1 && nameValue.AsSpan(firstSlash + 1, secondSlash - firstSlash - 1).Trim().Length > 0;
        var sex = record.Data("SEX");
        parts.Add(Fields(ScoreCategory.Identity, 10, ("GivenName", given), ("Surname", surname),
            ("Sex", sex is "M" or "F" or "X")));

        var birth = record.Child("BIRT");
        parts.Add(Fields(ScoreCategory.Birth, 15, ("BirthDate", HasDate(birth, data)),
            ("BirthPlace", Evidence.HasText(birth?.Child("PLAC")))));

        if (person.IsDead(year))
        {
            var death = record.Child("DEAT");
            parts.Add(Fields(ScoreCategory.Death, 10, ("DeathDate", HasDate(death, data)),
                ("DeathPlace", Evidence.HasText(death?.Child("PLAC"))), ("Burial", record.Child("BURI") is not null)));
        }

        var parentCount = 0;
        foreach (var (family, _) in person.AsChild)
            parentCount = Math.Max(parentCount, family.PartnerIds.Count);
        parts.Add(new ScorePart(ScoreCategory.Parents, 10, Math.Min(2, parentCount) / 2.0));

        if (person.AsPartner.Count > 0)
            parts.Add(new ScorePart(ScoreCategory.Family, 10, person.AsPartner.Average(family => FamilyScore(family, data))));

        var hasSources = false;
        var hasMedia = false;
        foreach (var node in Evidence.Descendants(record))
        {
            hasSources |= Evidence.IsCitation(node, data);
            hasMedia |= Evidence.IsMedia(node, data);
        }

        var facts = record.Children.Concat(person.AsPartner.SelectMany(family => family.Record.WithTag("MARR")));
        var possible = 0;
        var cited = 0;
        var documented = 0.0;
        foreach (var fact in facts)
        {
            if (Administrative.Contains(fact.Tag) || !Evidence.HasText(fact) &&
                (fact.Children.Count == 0 || fact.Children.All(child => Administrative.Contains(child.Tag))))
                continue;

            possible++;
            var best = 0.0;
            foreach (var source in Evidence.Descendants(fact))
                if (Evidence.IsCitation(source, data))
                    best = Math.Max(best, source.Data("QUAY") switch
                    {
                        "0" => .55, "1" => .7, "2" => .85, _ => 1
                    });
            if (best > 0)
                cited++;
            documented += best;
        }

        parts.Add(new ScorePart(ScoreCategory.Sources, 20, possible == 0 ? 0 : documented / possible, $"{cited}/{possible}"));
        hasSources |= cited > 0;

        var censusEvents = record.Children
            .Concat(person.AsChild.SelectMany(link => link.Family.Record.Children))
            .Concat(person.AsPartner.SelectMany(family => family.Record.Children));
        var censusYears = new HashSet<int>();
        foreach (var census in censusEvents)
            if (Evidence.IsCensus(census, data) && GedcomDates.Read(census.Data("DATE"), data.Version).Year is { } censusYear)
                censusYears.Add(censusYear);

        var expected = new List<int>();
        if (person.Birth.Year is { } born)
        {
            var lastYear = person.Death.Year ?? Math.Min(born + 110, year);
            foreach (var censusYear in DanishCensuses)
                if (censusYear >= born && censusYear <= lastYear)
                    expected.Add(censusYear);
        }
        else
        {
            foreach (var censusYear in DanishCensuses)
                if (censusYears.Contains(censusYear))
                    expected.Add(censusYear);
        }

        if (expected.Count > 0)
        {
            var found = expected.Count(censusYears.Contains);
            var missing = string.Join(", ", expected.Where(expectedYear => !censusYears.Contains(expectedYear)));
            parts.Add(new ScorePart(ScoreCategory.Census, 10, (double)found / expected.Count,
                missing.Length == 0 ? $"{found}/{expected.Count}" : $"{found}/{expected.Count} · {missing}"));
        }

        parts.Add(new ScorePart(ScoreCategory.Media, 5, hasMedia ? 1 : 0));

        if (person.IsDead(year))
            parts.Add(new ScorePart(ScoreCategory.Probate, 5,
                record.Child("PROB") is not null || record.Child("WILL") is not null ? 1 : 0));
        if (sex == "M" && person.Birth.Year is >= 1800 and <= 1920)
            parts.Add(new ScorePart(ScoreCategory.Military, 5, record.Children.Any(Evidence.IsMilitary) ? 1 : 0));

        return new PersonScore(record.Xref, person.Label, record.Number, person.Birth.Year, person.Death.Year,
            parts, hasSources, hasMedia);
    }

    private static double FamilyScore(Genealogy.Family family, Dataset data)
    {
        var marriage = family.Record.Child("MARR");
        var fields = 2;
        var points = (HasDate(marriage, data) ? 1.0 : 0) + (Evidence.HasText(marriage?.Child("PLAC")) ? 1 : 0);
        if (int.TryParse(family.Record.Data("NCHI"), out var children) && children > 0)
        {
            points += Math.Min(1, (double)family.Children.Count / children);
            fields++;
        }
        return points / fields;
    }

    private static bool HasDate(Node? node, Dataset dataset) =>
        node?.Data("DATE") is { Length: > 0 } value && GedcomDates.IsValid(value, dataset.Version);

    private static ScorePart Fields(ScoreCategory category, int weight, params (string Key, bool Present)[] fields)
    {
        var missing = fields.Where(field => !field.Present).Select(field => field.Key).ToArray();
        return new ScorePart(category, weight, 1.0 - (double)missing.Length / fields.Length, MissingFieldKeys: missing);
    }
}
