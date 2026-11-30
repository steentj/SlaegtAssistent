using System.Globalization;
using System.Resources;

namespace GedcomChecker.Core;

public sealed class Texts(bool english = false)
{
    private static readonly ResourceManager Resources = new("GedcomChecker.Core.Resources.Strings", typeof(Texts).Assembly);
    public CultureInfo Culture { get; } = CultureInfo.GetCultureInfo(english ? "en" : "da");

    public string this[string key] => Get(key);

    public string Get(string key, params object[] arguments)
    {
        var format = Resources.GetString(key, Culture) ?? key;
        return arguments.Length == 0 ? format : string.Format(Culture, format, arguments);
    }

    public string Message(Finding finding)
    {
        var arguments = finding.MessageArgs as object[] ?? finding.MessageArgs.ToArray();
        return Get(finding.MessageKey, arguments);
    }

    public string? StandardReference(Finding finding)
    {
        if (finding.StandardReference is { } reference)
        {
            var location = Get("StandardLocation", reference.Edition, reference.Pages, reference.Section);
            if (!string.IsNullOrEmpty(reference.TagPath))
                location = $"{location} ({reference.TagPath})";
            return reference.Related ? Get("RelatedStandardLocation", location) : location;
        }
        return finding.Severity == Severity.Error ? Get("ValidatorRuleReference") : null;
    }

    public string Variant(AdvisorVariant variant) => (variant.LabelKey, variant.Detail) switch
    {
        ("PlaceVariant", { } detail) => detail,
        ("TypedEvent", { } detail) => Get("Variant.TypedEvent", detail),
        _ => Get("Variant." + variant.LabelKey)
    };
}
