using System.Globalization;
using System.Numerics;

namespace SlaegtsAssistent.Core.FamilyTrees;

public enum FamilyTreeDirection { Both, Ancestors, Descendants }

public sealed record FamilyTreeDiagramNode(FamilyTreePerson Person, int Generation, bool IsSibling = false)
{
    public bool IsPartner { get; init; }
    public string Key { get; init; } = "";
    public bool CanToggle { get; init; }
    public bool IsExpanded { get; init; }
    public string? DescendantNumber { get; init; }
    public BigInteger? AncestorNumber { get; init; }

    public string Label => (DescendantNumber is { } number ? number + " " :
        AncestorNumber is { } ancestor ? "#" + ancestor.ToString(CultureInfo.InvariantCulture) + " " : "") +
        $"{Person.Name} ({FormatDate(Person.BirthDate)} - {FormatDate(Person.DeathDate)})";

    private static string FormatDate(string value) =>
        FamilyTreeIndex.ParseCompleteDate(value)?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "?";
}

public readonly record struct FamilyTreeDiagramEdge(int Parent, int Child);

public sealed record FamilyTreeDiagram(
    IReadOnlyList<FamilyTreeDiagramNode> Nodes, IReadOnlyList<FamilyTreeDiagramEdge> Edges)
{
    public static FamilyTreeDiagram Build(FamilyTreeIndex? index, string? probandId, IReadOnlySet<string> expanded,
        FamilyTreeDirection direction = FamilyTreeDirection.Both)
    {
        if (index?.Find(probandId) is not { } proband) return new([], []);

        var nodes = new List<FamilyTreeDiagramNode>
        {
            new(proband, 0) { DescendantNumber = FamilyTreeIndex.RootDescendantNumber, AncestorNumber = BigInteger.One }
        };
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
            var parents = direction != FamilyTreeDirection.Descendants && node.AncestorNumber is { } ancestorNumber
                ? index.NumberedParents(branch.PersonId, ancestorNumber)
                    .Where(parent => parent.Person is not null).DistinctBy(parent => parent.Person!.Id)
                    .Select(parent => new FamilyTreeDiagramNode(parent.Person!, node.Generation - 1) { AncestorNumber = parent.Number })
                : [];
            var children = direction != FamilyTreeDirection.Ancestors && node.Generation >= 0
                ? index.NumberedChildren(branch.PersonId, node.DescendantNumber)
                    .Select(child => new FamilyTreeDiagramNode(child.Person, node.Generation + 1) { DescendantNumber = child.Number })
                : [];
            var relatives = parents.Concat(children)
                .Where(relative => !branch.Contains(relative.Person.Id)).ToArray();

            var open = relatives.Length > 0 && expanded.Contains(node.Key);
            nodes[branch.Node] = node with { CanToggle = relatives.Length > 0, IsExpanded = open };
            if (!open) continue;

            foreach (var relative in relatives)
            {
                var isAncestor = relative.Generation < 0;
                var position = AddNode(relative, branch, isAncestor ? "f" : "b");
                edges.Add(isAncestor ? new(position, branch.Node) : new(branch.Node, position));
                if (branch.Node == 0 && isAncestor) rootParents.Add(position);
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
                        sibling = AddNode(new(child.Person, 0, IsSibling: true), root, "s");
                        rootGeneration.Add(child.Person.Id, sibling);
                    }
                    edges.Add(new(parent, sibling));
                }
            }
        }

        return new(nodes, edges);

        int AddNode(FamilyTreeDiagramNode node, Branch previous, string relation)
        {
            var position = nodes.Count;
            var id = node.Person.Id;
            var key = $"{nodes[previous.Node].Key}/{relation}{id.Length}:{id}";
            nodes.Add(node with { Key = key });
            pending.Enqueue(new(position, id, previous));
            return position;
        }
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
