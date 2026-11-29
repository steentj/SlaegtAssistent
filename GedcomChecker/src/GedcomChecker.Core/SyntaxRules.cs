namespace GedcomChecker.Core;

internal static class SyntaxRules
{
    private static readonly Dictionary<string, string[]> LegacyDomains = new(StringComparer.Ordinal)
    {
        ["SEX"] = ["M", "F", "U"],
        ["PEDI"] = ["adopted", "birth", "foster", "sealing"],
        ["QUAY"] = ["0", "1", "2", "3"],
        ["RESN"] = ["confidential", "locked", "privacy"],
        ["MEDI"] = ["audio", "book", "card", "electronic", "fiche", "film", "magazine",
            "manuscript", "map", "newspaper", "photo", "tombstone", "video"],
        ["ORDI"] = ["yes", "no"]
    };

    internal static Dictionary<Node, string> Check(Dataset data, CancellationToken cancellationToken)
    {
        var head = data.Roots.FirstOrDefault(node => node.Tag == "HEAD");
        var trailer = data.Roots.LastOrDefault(node => node.Tag == "TRLR");
        CheckBoundary(data, head, trailer);
        CheckHeader(data, head);
        CheckEncoding(data, head?.Child("CHAR"));

        var grammar = Grammar.For(data.Version);
        var states = new Dictionary<Node, string>();
        var pointers = new Dictionary<Node, string>();
        foreach (var node in data.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (node.Tag.StartsWith('_'))
            {
                data.Add("SYN-006", Severity.Tip, node, ".Extension", node.Tag);
                continue;
            }

            var parent = node.Parent;
            if (parent is not null && !states.ContainsKey(parent))
                continue;

            var entry = data.Version == GedcomVersion.V70 && node.Tag == "CONT" && parent is not null
                ? new Grammar.Entry("CONT", "-")
                : grammar.Resolve(parent is null ? "$" : states[parent], node);
            if (entry is null)
            {
                data.Add("SYN-006", Severity.Error, node, ".Context", node.Tag,
                    parent?.Tag ?? "0", VersionName(data.Version));
                continue;
            }

            states[node] = entry.Value.State;
            var pointer = node.Pointer;
            if (entry.Value.Target is { } target)
            {
                if (pointer is not null && (Parser.ValidXref(pointer, data.Version) ||
                    data.Version == GedcomVersion.V70 && pointer == "@VOID@"))
                    pointers.Add(node, target);
                else if (!(node.Value.Length == 0 && entry.Value.Payload.EndsWith('?')))
                    data.Add("SYN-011", Severity.Error, node, ".Expected", node.Tag, target);
            }
            else if (pointer is not null && !pointer.StartsWith("@#", StringComparison.Ordinal))
            {
                data.Add("SYN-011", Severity.Error, node, ".Forbidden", node.Tag, pointer);
            }
            else if (node.Value.StartsWith('@') && !node.Value.StartsWith("@@", StringComparison.Ordinal) &&
                (data.Version == GedcomVersion.V70 || !node.Value.StartsWith("@#", StringComparison.Ordinal)))
            {
                data.Add("SYN-011", Severity.Error, node, ".Forbidden", node.Tag, node.Value);
            }

            if (node.Tag == "DATE" && !GedcomDates.IsValid(node.Value, data.Version))
                data.Add("SYN-008", Severity.Error, node, "", node.Value);
            if (!ValidDomain(node, entry.Value, data.Version))
                data.Add("SYN-009", Severity.Error, node, "", node.Tag, node.Value);
        }
        return pointers;
    }

    internal static string VersionName(GedcomVersion version) => version switch
    {
        GedcomVersion.V55 => "5.5", GedcomVersion.V70 => "7.0", _ => "5.5.1"
    };

    private static void CheckBoundary(Dataset data, Node? head, Node? trailer)
    {
        var count = data.Document.Lines.Count;
        if (count == 0 || data.Document.Lines[0] != "0 HEAD")
            data.Findings.Add(data.Create("SYN-004", Severity.Error, count == 0 ? null : 1, null, ".Head"));
        if (count == 0 || data.Document.Lines[^1] != "0 TRLR")
            data.Findings.Add(data.Create("SYN-004", Severity.Error, count == 0 ? null : count, null, ".Trailer"));
        foreach (var node in data.Roots)
        {
            if (node.Tag == "HEAD" && node != head || node.Tag == "TRLR" && node != trailer)
                data.Add("SYN-004", Severity.Error, node, ".Repeated", node.Tag);
        }
    }

    private static void CheckHeader(Dataset data, Node? head)
    {
        if (head is null)
            return;
        var gedc = head.Child("GEDC");
        data.Document.DeclaredVersion = gedc?.Data("VERS");
        if (data.Version != GedcomVersion.V70)
        {
            Require(data, head, "SOUR");
            Require(data, head, "CHAR");
            Require(data, head, "SUBM");
        }
        if (gedc is null)
        {
            data.Add("SYN-005", Severity.Error, head, ".Missing", "HEAD", "GEDC");
            return;
        }
        Require(data, gedc, "VERS");
        if (data.Version != GedcomVersion.V70)
            Require(data, gedc, "FORM");
        if (gedc.Child("VERS") is { } version && !string.IsNullOrWhiteSpace(version.Value) &&
            version.Value != VersionName(data.Version) &&
            !(data.Version == GedcomVersion.V70 && version.Value.StartsWith("7.0.", StringComparison.Ordinal) &&
              version.Value[4..].Length > 0 && version.Value[4..].All(char.IsAsciiDigit)))
            data.Add("SYN-005", Severity.Error, version, ".Version", version.Value, VersionName(data.Version));
    }

    private static void Require(Dataset data, Node parent, string tag)
    {
        var child = parent.Child(tag);
        if (child is null || string.IsNullOrWhiteSpace(child.Value))
            data.Add("SYN-005", Severity.Error, child ?? parent, ".Missing", parent.Tag, tag);
    }

    private static void CheckEncoding(Dataset data, Node? charset)
    {
        var encoding = data.Document.Encoding;
        var declared = charset?.Value;
        if (encoding is "ANSEL" or "ANSI")
            data.Add("SYN-010", Severity.Warning, charset, ".Legacy", encoding);
        var matched = declared == encoding ||
            declared == "UNICODE" && encoding.StartsWith("UTF-16", StringComparison.Ordinal);
        if (data.Version == GedcomVersion.V70 ? encoding != "UTF-8" || charset is not null
            : charset is not null && !matched)
            data.Add("SYN-010", Severity.Warning, charset, ".Mismatch", declared ?? "UTF-8", encoding);
    }

    private static bool ContainsValue(ReadOnlySpan<char> allowed, ReadOnlySpan<char> value)
    {
        foreach (var range in allowed.Split('|'))
            if (allowed[range].SequenceEqual(value))
                return true;
        return false;
    }

    private static bool ValidDomain(Node node, Grammar.Entry entry, GedcomVersion version)
    {
        if (entry.Payload.StartsWith('='))
            return ContainsValue(entry.Payload.AsSpan(1), node.Value);
        if (entry.Payload.StartsWith('+'))
        {
            var allowed = entry.Payload.AsSpan(1);
            var listed = node.Value.AsSpan();
            foreach (var range in listed.Split(','))
                if (!ContainsValue(allowed, listed[range].Trim()))
                    return false;
            return true;
        }
        if (version == GedcomVersion.V70)
            return true;
        if (LegacyDomains.TryGetValue(node.Tag, out var values))
            return values.Contains(node.Value, StringComparer.OrdinalIgnoreCase);
        return node.Tag switch
        {
            "FORM" when node.Parent?.Tag == "GEDC" =>
                node.Value.Equals("LINEAGE-LINKED", StringComparison.OrdinalIgnoreCase),
            "STAT" when node.Parent?.Tag == "FAMC" =>
                node.Value.Equals("challenged", StringComparison.OrdinalIgnoreCase) ||
                node.Value.Equals("disproven", StringComparison.OrdinalIgnoreCase) ||
                node.Value.Equals("proven", StringComparison.OrdinalIgnoreCase),
            "ADOP" when node.Parent?.Tag == "FAMC" => node.Value is "HUSB" or "WIFE" or "BOTH",
            _ => true
        };
    }
}
