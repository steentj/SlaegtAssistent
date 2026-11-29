using System.Text.RegularExpressions;

namespace GedcomChecker.Core;

internal static partial class Advisor
{
    private static readonly (string Tag, string[] Names)[] EventTags =
    [
        ("CONF", ["konfirmation", "confirmation"]),
        ("BAPM", ["dåb", "baptism"]),
        ("BURI", ["begravelse", "burial"]),
        ("OCCU", ["erhverv", "occupation"]),
        ("MARR", ["vielse", "marriage"]),
        ("BIRT", ["fødsel", "birth"]),
        ("DEAT", ["død", "death"]),
        ("CENS", ["folketælling", "census"]),
        ("PROB", ["skifte", "probate"]),
        ("WILL", ["testamente", "will"]),
        ("IMMI", ["indvandring", "immigration"]),
        ("EMIG", ["udvandring", "emigration"]),
        ("RESI", ["bopæl", "residence"]),
        ("BLES", ["velsignelse", "blessing"]),
        ("CREM", ["kremering", "cremation"]),
        ("ENGA", ["forlovelse", "engagement"]),
        ("DIV", ["skilsmisse", "divorce"]),
        ("ADOP", ["adoption"]),
        ("EDUC", ["uddannelse", "education"]),
        ("GRAD", ["eksamen", "graduation"]),
        ("NATU", ["statsborgerskab", "naturalization"]),
        ("RETI", ["pensionering", "retirement"]),
        ("ORDN", ["ordination"]),
        ("FCOM", ["første nadver", "first communion"])
    ];

    internal static IReadOnlyList<AdvisorGroup> Build(Dataset data, Genealogy tree, CancellationToken cancellationToken)
    {
        var groups = new Dictionary<(string Id, string Topic), Dictionary<(string Label, string? Detail), List<Node>>>();
        foreach (var node in data.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (node.Record.Tag is not ("INDI" or "FAM") || node.Level == 0)
                continue;

            switch (node.Tag)
            {
                case "CENS": case "RESI": case "EVEN":
                    if (Evidence.CensusVariant(node, data) is { } census)
                        Add("001", "", census, node);
                    if (node.Tag == "EVEN" && node.Data("TYPE") is { } type)
                        foreach (var (tag, names) in EventTags)
                            if (type.Trim().Equals(tag, StringComparison.OrdinalIgnoreCase) ||
                                names.Contains(type.Trim(), StringComparer.OrdinalIgnoreCase))
                            {
                                Add("007", tag, "TypedEvent", node, tag);
                                break;
                            }
                    break;
                case "CHR": case "BAPM":
                    Add("002", "", node.Tag, node);
                    break;
                case "BURI":
                    Add("003", "", "BURI", node);
                    break;
                case "OCCU":
                    Add("008", "", "OCCU", node);
                    break;
                case "NOTE": case "SNOTE": case "DEAT":
                    CheckFreeText(node);
                    break;
                case "PLAC":
                    CheckPlace(node);
                    break;
                case "DATE":
                    if (Uncertainty().Match(node.Value) is { Success: true } qualifier)
                        Add("005", "", qualifier.Value.Trim().ToUpperInvariant(), node);
                    else if (node.Value.Contains('?'))
                        Add("005", "", "?", node);
                    break;
                case "SOUR" when Evidence.IsCitation(node, data):
                    Add("006", "", "SOUR", node);
                    Add("010", "", Evidence.HasText(node.Child("PAGE")) ? "WithPage" : "WithoutPage", node);
                    break;
                case "NAME" when node.Parent?.Tag == "INDI" && Evidence.HasText(node):
                    var slash = node.Value.IndexOf('/');
                    var secondSlash = slash >= 0 ? node.Value.IndexOf('/', slash + 1) : -1;
                    Add("009", "Slash", secondSlash > slash ? "WithSlash" : "WithoutSlash", node);
                    var given = Evidence.HasText(node.Child("GIVN"));
                    var surname = Evidence.HasText(node.Child("SURN"));
                    Add("009", "Pieces", (given, surname) switch
                    {
                        (true, true) => "BothPieces", (true, false) => "GivenOnly",
                        (false, true) => "SurnameOnly", _ => "NoPieces"
                    }, node);
                    break;
            }
        }

        var result = new List<AdvisorGroup>();
        foreach (var (key, variants) in groups.OrderBy(pair => pair.Key.Id).ThenBy(pair => pair.Key.Topic, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (key.Id == "007")
            {
                foreach (var node in data.Nodes)
                    if (node.Tag == key.Topic && node.Record.Tag is "INDI" or "FAM" && node.Level == 1)
                        Add("007", key.Topic, key.Topic, node);
                variants.TryAdd((key.Topic, null), []);
            }
            else if (variants.Count < 2)
            {
                continue;
            }

            var distributions = variants.Select(pair => new AdvisorVariant(pair.Key.Label, pair.Key.Detail,
                    pair.Value.Select(node => Affected(node, data, tree)).ToArray()))
                .OrderByDescending(variant => variant.Count)
                .ThenBy(variant => variant.LabelKey == "TypedEvent")
                .ThenBy(variant => variant.LabelKey, StringComparer.Ordinal)
                .ToArray();
            var example = distributions[0].Records[0];
            var topic = key.Id == "004" ? distributions[0].Detail!.Split(',')[0].Trim() : key.Topic;
            var suffix = key.Id == "009" ? "." + key.Topic : "";
            var id = "RÅD-" + key.Id;
            result.Add(new AdvisorGroup(data.Create(id, Severity.Tip, example.Line, example.Xref,
                suffix, topic), distributions));
        }

        return result;

        void Add(string id, string topic, string label, Node node, string? detail = null)
        {
            var key = (id, topic);
            if (!groups.TryGetValue(key, out var variants))
            {
                variants = [];
                groups.Add(key, variants);
            }
            var variant = (label, detail);
            if (!variants.TryGetValue(variant, out var matches))
            {
                matches = [];
                variants.Add(variant, matches);
            }
            matches.Add(node);
        }

        void CheckPlace(Node node)
        {
            var name = node.Value.Trim();
            if (name.Length == 0)
                return;
            var comma = name.IndexOf(',');
            var first = comma < 0 ? name : name[..comma];
            var key = Evidence.Normalize(first.Trim());
            key = key switch
            {
                "kjøbenhavn" or "copenhagen" or "kobenhavn" => "københavn",
                "aalborg" => "alborg",
                "aarhus" => "arhus",
                "aabenraa" => "abenra",
                _ => key
            };
            if (key.Length == 0)
                return;
            Add("004", key, "PlaceVariant", node, name);
        }

        void CheckFreeText(Node node)
        {
            var text = Evidence.ExpandedText(node, data);
            if (node.Record.Child("BURI") is null && Evidence.Includes(text, "begrav", "gravlagt", "buried", "burial"))
                Add("003", "", node.Tag, node);
            if (node.Tag == "DEAT")
                return;
            if (Evidence.Includes(text, "kilde:", "kirkebog", "source:", "parish register", "arkivalieronline"))
                Add("006", "", node.Tag, node);
            if (Evidence.Includes(text, "erhverv:", "beskæftigelse:", "arbejdede som", "occupation:", "worked as"))
                Add("008", "", node.Tag, node);
        }
    }

    private static AffectedRecord Affected(Node node, Dataset data, Genealogy tree)
    {
        var record = node.Record;
        var name = tree.People.TryGetValue(record, out var person) ? person.Label :
            tree.Families.TryGetValue(record, out var family) ?
                string.Join(" / ", family.Partners.Select(partner => partner.Person.Label).Distinct()) : "";
        var relevantChildren = node.Children.Where(child => child.Tag is "DATE" or "TYPE" or "SOUR" or "PLAC")
            .Take(3).Select(child => data.Document.Lines[child.Number - 1]);
        var example = string.Join(Environment.NewLine, relevantChildren.Prepend(data.Document.Lines[node.Number - 1]));
        return new AffectedRecord(record.Xref, name, node.Number, record.Number, example);
    }

    [GeneratedRegex(@"^(?:ABT |EST |CAL |ca\.? |circa )", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Uncertainty();
}
