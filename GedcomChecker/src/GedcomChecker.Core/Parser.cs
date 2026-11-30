using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GedcomChecker.Core;

internal static partial class Parser
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static Dataset Parse(byte[] bytes, GedcomVersion? requestedVersion, CancellationToken cancellationToken)
    {
        var (text, encoding) = Decode(bytes);
        var lines = text.Split(["\r\n", "\n\r", "\r", "\n"], StringSplitOptions.None);
        if (lines[^1].Length == 0)
            Array.Resize(ref lines, lines.Length - 1);
        var version = requestedVersion ?? GedcomVersions.FromDeclaration(ReadHeaderVersion(lines, cancellationToken))
            ?? GedcomVersion.V551;
        var result = new Dataset(new GedcomDocument(lines, encoding), version);
        var parents = new List<Node>();
        var previousLevel = -1;
        Node? previous = null;

        for (var i = 0; i < lines.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var raw = lines[i];
            var match = LinePattern().Match(raw);
            var number = i + 1;
            if (!match.Success || match.Groups["tag"].ValueSpan.SequenceEqual("_") || HasForbiddenCharacters(raw, version))
            {
                result.Findings.Add(result.Create("SYN-001", Severity.Error, number,
                    parents.Count == 0 ? null : parents[0].Xref, ""));
                continue;
            }

            var levelToken = match.Groups["level"].Value;
            if (!int.TryParse(levelToken, NumberStyles.None, CultureInfo.InvariantCulture, out var level))
            {
                result.Findings.Add(result.Create("SYN-002", Severity.Error, number,
                    parents.Count == 0 ? null : parents[0].Xref, ".Level", levelToken));
                continue;
            }

            while (parents.Count > 0 && parents[^1].Level >= level)
                parents.RemoveAt(parents.Count - 1);
            var parent = parents.Count == 0 ? null : parents[^1];
            var xref = match.Groups["xref"].Success ? match.Groups["xref"].Value : null;
            var node = new Node(number, level, match.Groups["tag"].Value, xref, match.Groups["value"].Value, parent);
            if ((levelToken.Length > 1 && levelToken[0] == '0') || (version != GedcomVersion.V70 && level > 99))
                result.Add("SYN-002", Severity.Error, node, ".Level", levelToken);
            if (level - 1 > previousLevel)
                result.Add("SYN-002", Severity.Error, node, ".Jump", Math.Max(0, previousLevel), level);

            if (xref is not null)
            {
                if (level != 0 || !ValidXref(xref, version))
                    result.Add("SYN-003", Severity.Error, node, ".Xref", xref);
                else if (!result.References.TryAdd(xref, node))
                    result.Add("SYN-003", Severity.Error, node, ".Duplicate", xref);
            }
            else if (level == 0 && version != GedcomVersion.V70 && Grammar.NeedsXref(node.Tag, version))
            {
                result.Add("SYN-003", Severity.Error, node, ".Missing", node.Tag);
            }

            if (version != GedcomVersion.V70 && raw.Length > 255)
            {
                var length = raw.EnumerateRunes().Count();
                if (length > 255)
                    result.Add("SYN-003", Severity.Error, node, ".Length", length);
            }

            if (node.Tag is "CONT" or "CONC")
            {
                var followsParentOrContinuation = previous == parent ||
                    (previous?.Parent == parent && previous?.Tag is "CONT" or "CONC");
                var hasText = parent is not null && (parent.Value.Length > 0 ||
                    (version == GedcomVersion.V70 && node.Tag == "CONT"));
                if (!hasText || parent!.Pointer is not null || level - 1 != parent.Level ||
                    previous?.Number != number - 1 || !followsParentOrContinuation)
                    result.Add("SYN-007", Severity.Error, node, "", node.Tag);
            }

            result.Nodes.Add(node);
            if (parent is not null)
                parent.Add(node);
            else if (level == 0)
                result.Roots.Add(node);
            parents.Add(node);
            previousLevel = level;
            previous = node;
        }
        return result;
    }

    private static string? ReadHeaderVersion(string[] lines, CancellationToken cancellationToken)
    {
        var head = Array.IndexOf(lines, "0 HEAD");
        if (head < 0)
            return null;

        var inGedc = false;
        for (var i = head + 1; i < lines.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var match = LinePattern().Match(lines[i]);
            if (!match.Success || !int.TryParse(match.Groups["level"].ValueSpan, NumberStyles.None,
                    CultureInfo.InvariantCulture, out var level))
                continue;

            var tag = match.Groups["tag"].ValueSpan;
            if (level == 0)
                break;
            if (level == 1)
            {
                if (inGedc)
                    break;
                inGedc = tag.SequenceEqual("GEDC");
            }
            else if (level == 2 && inGedc && tag.SequenceEqual("VERS"))
            {
                return match.Groups["value"].Value;
            }
        }
        return null;
    }

    internal static bool IsPointer(string value) =>
        value.Length > 2 && value[0] == '@' && value[^1] == '@' &&
        value.AsSpan(1, value.Length - 2).IndexOf('@') < 0 && !value.Any(char.IsWhiteSpace);

    internal static bool ValidXref(string value, GedcomVersion version) =>
        IsPointer(value) && (version == GedcomVersion.V70
            ? value != "@VOID@" && Xref70().IsMatch(value)
            : value.Length <= 22 && (char.IsAsciiLetterOrDigit(value[1]) || value[1] == '_'));

    private static bool HasForbiddenCharacters(string line, GedcomVersion version)
    {
        foreach (var ch in line)
        {
            if (ch < ' ' && ch != '\t' || ch is '\ufffe' or '\uffff' ||
                (version == GedcomVersion.V70 && ch is >= '\u007f' and <= '\u009f'))
                return true;
        }
        return false;
    }

    private static (string Text, string Encoding) Decode(byte[] bytes)
    {
        var data = bytes.AsSpan();
        var utf8Bom = data.StartsWith(new byte[] { 0xef, 0xbb, 0xbf });
        if (utf8Bom)
            data = data[3..];
        else if (data.StartsWith(new byte[] { 0xff, 0xfe }))
            return (Encoding.Unicode.GetString(data[2..]), "UTF-16LE");
        else if (data.StartsWith(new byte[] { 0xfe, 0xff }))
            return (Encoding.BigEndianUnicode.GetString(data[2..]), "UTF-16BE");

        var header = Encoding.ASCII.GetString(data[..Math.Min(data.Length, 65536)]);
        var declared = Charset().Match(header).Groups[1].Value;
        try
        {
            var text = StrictUtf8.GetString(data);
            if (utf8Bom || data.ContainsAnyInRange((byte)128, (byte)255))
                return (text, "UTF-8");
            return (text, declared is "ASCII" or "ANSEL" or "ANSI" ? declared : "UTF-8");
        }
        catch (DecoderFallbackException)
        {
            return declared == "ANSEL" ? (Ansel.Decode(data), "ANSEL") : (Windows1252(data), "ANSI");
        }
    }

    private static string Windows1252(ReadOnlySpan<byte> data)
    {
        const string special = "€\u0081‚ƒ„…†‡ˆ‰Š‹Œ\u008dŽ\u008f\u0090‘’“”•–—˜™š›œ\u009džŸ";
        var text = new StringBuilder(data.Length);
        foreach (var code in data)
            text.Append(code is >= 128 and < 160 ? special[code - 128] : (char)code);
        return text.ToString();
    }

    [GeneratedRegex(@"^(?<level>[+-]?[0-9]+) (?:(?<xref>@[^ ]*) )?(?<tag>[A-Z_][A-Z0-9_]*)(?: (?<value>.*))?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex LinePattern();

    [GeneratedRegex(@"(?:^|[\r\n])1 CHAR ([A-Z0-9-]+)(?:[\r\n]|$)", RegexOptions.CultureInvariant)]
    private static partial Regex Charset();

    [GeneratedRegex(@"^@[A-Z0-9_]+@$", RegexOptions.CultureInvariant)]
    private static partial Regex Xref70();
}
