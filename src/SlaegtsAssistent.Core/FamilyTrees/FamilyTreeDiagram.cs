using System.Globalization;

namespace SlaegtsAssistent.Core.FamilyTrees;

public enum FamilyTreeDirection { Both, Ancestors, Descendants }

public sealed record FamilyTreeDiagramNode(FamilyTreePerson Person, int Generation, bool IsSibling = false)
{
    public bool IsPartner { get; init; }
    public string Key { get; init; } = "";
    public bool CanToggle { get; init; }
    public bool IsExpanded { get; init; }

    public string Label => $"{Person.Name} ({FormatDate(Person.BirthDate)} - {FormatDate(Person.DeathDate)})";

    private static string FormatDate(string value)
    {
        var yearStart = value.LastIndexOfAny([' ', '.']) + 1;
        var year = value.AsSpan(yearStart);
        if (year.Length is < 1 or > 5 || !int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number is < 1 or > 9999)
            return "?";

        var normalized = value[..yearStart] + number.ToString("D4", CultureInfo.InvariantCulture);
        return DateOnly.TryParseExact(normalized, ["d MMM yyyy", "dd MMM yyyy", "dd.MM.yyyy"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
            : "?";
    }
}

public readonly record struct FamilyTreeDiagramEdge(int Parent, int Child);

public sealed record FamilyTreeDiagram(
    IReadOnlyList<FamilyTreeDiagramNode> Nodes, IReadOnlyList<FamilyTreeDiagramEdge> Edges)
{
    public static FamilyTreeDiagram Build(FamilyTreeIndex? index, string? probandId, IReadOnlySet<string> expanded,
        FamilyTreeDirection direction = FamilyTreeDirection.Both)
    {
        if (index?.Find(probandId) is not { } proband) return new([], []);

        var nodes = new List<FamilyTreeDiagramNode> { new(proband, 0) };
        var partners = index.Partners(proband.Id);
        nodes.AddRange(partners.Select(partner => new FamilyTreeDiagramNode(partner, 0)
        {
            IsPartner = true,
            Key = $"/p{partner.Id.Length}:{partner.Id}"
        }));
        var edges = new List<FamilyTreeDiagramEdge>();
        var root = new Branch(0, proband.Id, null);
        var pending = new Queue<Branch>();
        var rootParents = new List<int>();
        var rootGeneration = Enumerable.Range(1, partners.Count).ToDictionary(node => nodes[node].Person.Id, StringComparer.Ordinal);

        pending.Enqueue(root);
        while (pending.TryDequeue(out var branch))
        {
            var node = nodes[branch.Node];
            var parents = direction != FamilyTreeDirection.Descendants && (node.Generation < 0 || branch.Node == 0)
                ? ParentsOf(index, branch.PersonId) : [];
            var children = direction != FamilyTreeDirection.Ancestors && node.Generation >= 0
                ? index.Children(branch.PersonId).Select(child => child.Person) : [];
            var relatives = parents.Select(person => (Person: person, Direction: -1))
                .Concat(children.Select(person => (Person: person, Direction: 1)))
                .Where(relative => !branch.Contains(relative.Person.Id)).ToArray();

            var open = relatives.Length > 0 && expanded.Contains(node.Key);
            nodes[branch.Node] = node with { CanToggle = relatives.Length > 0, IsExpanded = open };
            if (!open) continue;

            foreach (var (person, step) in relatives)
            {
                var generation = node.Generation + step;
                var position = AddNode(person, generation, branch, step < 0 ? "f" : "b");
                edges.Add(step < 0 ? new(position, branch.Node) : new(branch.Node, position));
                if (branch.Node == 0 && step < 0) rootParents.Add(position);
            }

            if (branch.Node != 0) continue;
            foreach (var parent in rootParents)
            {
                foreach (var child in index.Children(nodes[parent].Person.Id))
                {
                    if (child.Person.Id == proband.Id || rootParents.Any(item => nodes[item].Person.Id == child.Person.Id))
                        continue;

                    if (!rootGeneration.TryGetValue(child.Person.Id, out var sibling))
                    {
                        sibling = AddNode(child.Person, 0, root, "s", isSibling: true);
                        rootGeneration.Add(child.Person.Id, sibling);
                    }
                    edges.Add(new(parent, sibling));
                }
            }
        }

        return new(nodes, edges);

        int AddNode(FamilyTreePerson person, int generation, Branch previous, string relation, bool isSibling = false)
        {
            var position = nodes.Count;
            var key = $"{nodes[previous.Node].Key}/{relation}{person.Id.Length}:{person.Id}";
            nodes.Add(new(person, generation, isSibling) { Key = key });
            pending.Enqueue(new(position, person.Id, previous));
            return position;
        }
    }

    private static IEnumerable<FamilyTreePerson> ParentsOf(FamilyTreeIndex index, string personId)
    {
        var parents = index.Parents(personId);
        if (parents.Father is { } father) yield return father;
        if (parents.Mother is { } mother && mother.Id != parents.Father?.Id) yield return mother;
    }

    private sealed record Branch(int Node, string PersonId, Branch? Previous)
    {
        public bool Contains(string id)
        {
            for (Branch? branch = this; branch is not null; branch = branch.Previous)
                if (branch.PersonId == id) return true;
            return false;
        }
    }
}
