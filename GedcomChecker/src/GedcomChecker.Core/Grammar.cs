namespace GedcomChecker.Core;

internal sealed class Grammar(string name)
{
    private static readonly Grammar V55 = new("55");
    private static readonly Grammar V551 = new("551");
    private static readonly Grammar V70 = new("70");

    private readonly Dictionary<(string Parent, string Tag), Entry[]> rules = Read(name);
    internal readonly record struct Entry(string State, string Payload)
    {
        internal bool AllowsPointer => Payload.StartsWith('@');
        internal string? Target => AllowsPointer ? Payload[1..].TrimEnd('?') : null;
    }

    internal static Grammar For(GedcomVersion version) => version switch
    {
        GedcomVersion.V55 => V55,
        GedcomVersion.V70 => V70,
        _ => V551
    };

    internal static bool NeedsXref(string tag, GedcomVersion version) =>
        (tag is not ("HEAD" or "TRLR") && For(version).rules.ContainsKey(("$", tag)));

    internal Entry? Resolve(string parent, Node node)
    {
        if (!rules.TryGetValue((parent, node.Tag), out var entries))
            return null;
        if (entries.Length == 1)
            return entries[0];
        var pointer = node.Pointer is not null;
        foreach (var entry in entries)
            if (pointer == entry.AllowsPointer)
                return entry;
        return entries[0];
    }

    private static Dictionary<(string, string), Entry[]> Read(string name)
    {
        using var stream = typeof(Grammar).Assembly.GetManifestResourceStream($"GedcomChecker.Core.Grammar.{name}.tsv")!;
        using var reader = new StreamReader(stream);
        var parsed = new List<(string Parent, string Tag, Entry Rule)>();
        while (reader.ReadLine() is { } line)
        {
            var cells = line.Split('\t');
            parsed.Add((cells[0], cells[1], new Entry(cells[2], cells[3])));
        }
        return parsed.GroupBy(row => (row.Parent, row.Tag))
            .ToDictionary(group => group.Key, group => group.Select(row => row.Rule).ToArray());
    }
}
