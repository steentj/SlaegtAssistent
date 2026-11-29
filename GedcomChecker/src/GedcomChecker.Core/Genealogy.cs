namespace GedcomChecker.Core;

internal sealed class Genealogy
{
    internal sealed class Person(Node record, GedcomVersion version)
    {
        internal Node Record { get; } = record;
        internal Node? Name => Record.Child("NAME");
        internal string Label => Name?.Value.Replace("/", "").Trim() ?? "";
        internal Node? BirthNode => Record.Child("BIRT")?.Child("DATE");
        internal Node? DeathNode => Record.Child("DEAT")?.Child("DATE");
        internal DateSpan Birth { get; } = GedcomDates.Read(record.Child("BIRT")?.Data("DATE"), version);
        internal DateSpan Death { get; } = GedcomDates.Read(record.Child("DEAT")?.Data("DATE"), version);
        internal bool IsDead(int year) => Record.Child("DEAT") is not null ||
            Record.Child("BURI") is not null || Record.Child("CREM") is not null ||
            Birth.Latest?.Year < year - 110;
        internal List<(Family Family, Node Link)> AsChild { get; } = [];
        internal List<Family> AsPartner { get; } = [];
        internal List<(Person Parent, Node Link)> Parents { get; } = [];
    }

    internal sealed class Family(Node record)
    {
        internal Node Record { get; } = record;
        internal List<(Person Person, Node Link)> Partners { get; } = [];
        internal List<(Person Person, Node Link)> Children { get; } = [];
        internal HashSet<string> ChildIds { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> PartnerIds { get; } = new(StringComparer.Ordinal);
    }

    internal Genealogy(Dataset data, CancellationToken cancellationToken)
    {
        foreach (var root in data.Roots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (root.Tag == "INDI")
                People.Add(root, new Person(root, data.Version));
            else if (root.Tag == "FAM")
                Families.Add(root, new Family(root));
        }

        foreach (var family in Families.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var link in family.Record.Children)
            {
                var pointer = link.Pointer;
                if (link.Tag is not ("CHIL" or "HUSB" or "WIFE") || pointer is null ||
                    !data.References.TryGetValue(pointer, out var target) || !People.TryGetValue(target, out var person))
                    continue;

                if (link.Tag == "CHIL")
                {
                    if (!family.ChildIds.Add(pointer))
                        continue;
                    family.Children.Add((person, link));
                    person.AsChild.Add((family, link));
                }
                else
                {
                    family.Partners.Add((person, link));
                    if (family.PartnerIds.Add(pointer))
                        person.AsPartner.Add(family);
                }
            }

            foreach (var child in family.Children)
                foreach (var partner in family.Partners)
                    child.Person.Parents.Add((partner.Person, child.Link));
        }
    }

    internal Dictionary<Node, Person> People { get; } = [];
    internal Dictionary<Node, Family> Families { get; } = [];
}
