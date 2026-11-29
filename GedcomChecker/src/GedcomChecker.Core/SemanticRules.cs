namespace GedcomChecker.Core;

internal static class SemanticRules
{
    internal static void Check(Dataset data, Genealogy tree, Dictionary<Node, string> pointers,
        int year, CancellationToken cancellationToken)
    {
        var cited = new HashSet<Node>();
        var links = new HashSet<(Node Record, string Tag, string Xref)>();
        foreach (var (pointer, expected) in pointers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (data.Version == GedcomVersion.V70 && pointer.Value == "@VOID@")
                continue;
            if (!data.References.TryGetValue(pointer.Value, out var target))
                data.Add("SEM-001", Severity.Error, pointer, ".Missing", pointer.Tag, pointer.Value);
            else if (target.Tag != expected)
                data.Add("SEM-001", Severity.Error, pointer, ".Type", pointer.Tag, pointer.Value, target.Tag, expected);
            else if (expected == "SOUR")
                cited.Add(target);
            else if (pointer.Tag is "FAMC" or "FAMS" && pointer.Parent?.Tag == "INDI")
                links.Add((pointer.Record, pointer.Tag, pointer.Value));
        }

        var names = new Dictionary<(string Name, int Year), Genealogy.Person>();
        foreach (var person in tree.People.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CheckPerson(data, person, tree, names, year);
        }

        foreach (var family in tree.Families.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CheckFamily(data, family, links);
        }

        CheckCycles(data, tree, cancellationToken);
        foreach (var source in data.Roots)
            if (source.Tag == "SOUR" && !cited.Contains(source))
                data.Add("SEM-013", Severity.Tip, source, "", source.Xref ?? "");
    }

    private static void CheckPerson(Dataset data, Genealogy.Person person, Genealogy tree,
        Dictionary<(string, int), Genealogy.Person> names, int year)
    {
        var record = person.Record;
        var xref = record.Xref ?? "";
        var familyLinks = 0;
        foreach (var link in record.Children)
        {
            if (link.Tag is not ("FAMC" or "FAMS") || link.Pointer is not { } pointer ||
                !data.References.TryGetValue(pointer, out var target) ||
                !tree.Families.TryGetValue(target, out var family))
                continue;

            if (link.Tag == "FAMC")
                familyLinks++;
            var members = link.Tag == "FAMC" ? family.ChildIds : family.PartnerIds;
            if (!members.Contains(xref))
                data.Add("SEM-002", Severity.Error, link, ".Person", xref, link.Tag, pointer,
                    link.Tag == "FAMC" ? "CHIL" : "HUSB/WIFE");
        }

        if (person.AsChild.Count == 0 && person.AsPartner.Count == 0)
            data.Add("SEM-008", Severity.Warning, record, "", xref);
        if (person.Birth.Earliest is { } born && person.Death.Latest is { } died && born > died)
            data.Add("SEM-004", Severity.Error, person.DeathNode, "", xref);
        if (familyLinks > 1)
        {
            foreach (var link in record.WithTag("FAMC"))
                if (string.IsNullOrWhiteSpace(link.Data("PEDI")))
                    data.Add("SEM-014", Severity.Tip, link, "", xref, link.Value);
        }
        if (person.Birth.Latest is { } latestBirth && latestBirth.Year < year - 110 &&
            person.DeathNode is null)
            data.Add("SEM-015", Severity.Tip, record, "", xref, year - latestBirth.Year);

        if (person.Birth.Year is not { } birthYear || person.Name is null)
            return;
        var name = Evidence.Normalize(person.Label);
        if (name.Length == 0)
            return;
        foreach (var possibleYear in new[] { birthYear, birthYear - 1, birthYear + 1 })
        {
            if (!names.TryGetValue((name, possibleYear), out var other))
                continue;
            data.Add("SEM-012", Severity.Tip, person.Name, "", person.Label, birthYear,
                other.Record.Xref ?? "", possibleYear);
            break;
        }
        names.TryAdd((name, birthYear), person);
    }

    private static void CheckFamily(Dataset data, Genealogy.Family family,
        HashSet<(Node Record, string Tag, string Xref)> links)
    {
        var record = family.Record;
        var xref = record.Xref ?? "";
        if (family.PartnerIds.Count + family.ChildIds.Count(id => !family.PartnerIds.Contains(id)) < 2)
            data.Add("SEM-009", Severity.Warning, record, "", xref);

        if (record.Child("HUSB") is { Pointer: { } husband } &&
            record.Child("WIFE") is { Pointer: { } wife } && husband == wife &&
            !(data.Version == GedcomVersion.V70 && husband == "@VOID@"))
            data.Add("SEM-010", Severity.Error, record.Child("WIFE"), "", husband, xref);

        foreach (var (person, link) in family.Children)
            if (!links.Contains((person.Record, "FAMC", xref)))
                data.Add("SEM-002", Severity.Error, link, ".Family", xref, link.Tag, link.Value, "FAMC");

        foreach (var (person, link) in family.Partners)
        {
            if (!links.Contains((person.Record, "FAMS", xref)))
                data.Add("SEM-002", Severity.Error, link, ".Family", xref, link.Tag, link.Value, "FAMS");
            var mother = link.Tag == "WIFE";
            var expected = mother ? "F" : "M";
            if (person.Record.Data("SEX") is "F" or "M" && person.Record.Data("SEX") != expected)
                data.Add("SEM-011", Severity.Tip, link, "", link.Tag, link.Value, person.Record.Data("SEX")!);

            foreach (var marriage in record.WithTag("MARR"))
            {
                var date = GedcomDates.Read(marriage.Data("DATE"), data.Version);
                if (date.Latest < person.Birth.Earliest || date.Earliest > person.Death.Latest)
                    data.Add("SEM-007", Severity.Warning, marriage.Child("DATE") ?? marriage, "", link.Value);
            }

            foreach (var (child, childLink) in family.Children)
            {
                var pedigree = child.Record.WithTag("FAMC").FirstOrDefault(item => item.Pointer == xref)?.Data("PEDI");
                if (pedigree is not null && !pedigree.Equals("birth", StringComparison.OrdinalIgnoreCase))
                    continue;

                var limit = mother ? 50 : 70;
                var minAge = Age(person.Birth.Latest, child.Birth.Earliest);
                var maxAge = Age(person.Birth.Earliest, child.Birth.Latest);
                if (minAge > limit || maxAge < 15)
                    data.Add("SEM-005", Severity.Warning, childLink, "", link.Value, childLink.Value,
                        (minAge > limit ? minAge : maxAge)!.Value, 15, limit);

                if (person.Death.Latest is { } death && child.Birth.Earliest is { } birth &&
                    death < birth && (mother || death <= DateOnly.MaxValue.AddMonths(-9) && death.AddMonths(9) < birth))
                    data.Add("SEM-006", Severity.Error, childLink, mother ? ".Mother" : ".Father",
                        childLink.Value, link.Value);
            }
        }
    }

    private static int? Age(DateOnly? birth, DateOnly? at)
    {
        if (birth is not { } start || at is not { } finish)
            return null;
        var age = finish.Year - start.Year;
        return start.AddYears(age) > finish ? age - 1 : age;
    }

    private static void CheckCycles(Dataset data, Genealogy tree, CancellationToken cancellationToken)
    {
        var colors = new Dictionary<Genealogy.Person, bool>();
        var stack = new Stack<(Genealogy.Person Person, int NextParent)>();
        foreach (var person in tree.People.Values)
        {
            if (!colors.TryAdd(person, false))
                continue;
            stack.Push((person, 0));
            while (stack.TryPop(out var frame))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (frame.NextParent == frame.Person.Parents.Count)
                {
                    colors[frame.Person] = true;
                    continue;
                }

                var (parent, link) = frame.Person.Parents[frame.NextParent];
                stack.Push((frame.Person, frame.NextParent + 1));
                if (colors.TryAdd(parent, false))
                    stack.Push((parent, 0));
                else if (!colors[parent])
                    data.Add("SEM-003", Severity.Error, link, "", parent.Record.Xref ?? "");
            }
        }
    }
}
