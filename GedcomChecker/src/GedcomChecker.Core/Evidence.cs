using System.Globalization;
using System.Text;

namespace GedcomChecker.Core;

internal static class Evidence
{
    internal static bool HasText(Node? node) => node is not null && !string.IsNullOrWhiteSpace(node.Value);

    internal static bool IsCitation(Node node, Dataset data) =>
        node.Tag == "SOUR" && node.Parent is not null && node.Record.Tag is "INDI" or "FAM" &&
        IsReferenceOrText(node, data, "SOUR");

    internal static bool IsMedia(Node node, Dataset data) => node.Tag == "OBJE" &&
        (node.Pointer is { } xref
            ? data.References.TryGetValue(xref, out var target) && target.Tag == "OBJE" && HasText(target.Child("FILE")) ||
              data.Version == GedcomVersion.V55 && target?.Tag == "OBJE" && target.Child("BLOB") is not null
            : HasText(node.Child("FILE")));

    internal static bool IsReferenceOrText(Node node, Dataset data, string type)
    {
        if (node.Pointer is { } pointer)
            return data.References.TryGetValue(pointer, out var target) && target.Tag == type;
        return HasText(node);
    }

    internal static string ExpandedText(Node node, Dataset data)
    {
        if (node.Pointer is { } pointer && data.References.TryGetValue(pointer, out var target))
        {
            if (target.Tag == "SOUR")
                return string.Join(' ', target.Data("TITL"), target.Data("ABBR"), target.Data("TEXT"), node.Data("PAGE"));
            if (target.Tag is "NOTE" or "SNOTE")
                node = target;
        }
        return string.Concat(new[] { node.Value }.Concat(node.Children
            .Where(child => child.Tag is "CONC" or "CONT")
            .Select(child => child.Tag == "CONT" ? " " + child.Value : child.Value)));
    }

    internal static bool IsCensus(Node node, Dataset data) => CensusVariant(node, data) is not null;

    internal static string? CensusVariant(Node node, Dataset data)
    {
        if (node.Tag == "CENS")
            return "CENS";
        if (node.Tag == "EVEN" && IsCensusText(node.Data("TYPE")))
            return "CensusEvent";
        if (node.Tag == "RESI" && node.WithTag("SOUR").Any(source => IsCensusText(ExpandedText(source, data))))
            return "CensusResidence";
        return null;
    }

    internal static bool IsMilitary(Node node) => node.Tag is "MILT" or "_MILT" ||
        node.Tag == "EVEN" && Includes(node.Data("TYPE"), "lægdsrull", "session", "militær", "military", "conscription");

    internal static bool IsCensusText(string? value) => Includes(value, "folketælling", "census");

    internal static bool Includes(string? value, params string[] terms) =>
        value is not null && terms.Any(term => value.Contains(term, StringComparison.OrdinalIgnoreCase));

    internal static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        var needSpace = false;
        foreach (var ch in text.Normalize(NormalizationForm.FormD))
        {
            if (char.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;
            if (!char.IsLetterOrDigit(ch))
            {
                needSpace = result.Length > 0;
                continue;
            }

            if (needSpace)
                result.Append(' ');
            result.Append(char.ToLowerInvariant(ch));
            needSpace = false;
        }
        return result.ToString();
    }

    internal static IEnumerable<Node> Descendants(Node record)
    {
        var stack = new Stack<Node>();
        stack.Push(record);
        while (stack.TryPop(out var node))
        {
            if (node != record)
                yield return node;
            for (var i = node.Children.Count - 1; i >= 0; i--)
                stack.Push(node.Children[i]);
        }
    }
}
