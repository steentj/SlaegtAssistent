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

    public string Variant(AdvisorVariant variant) => (variant.LabelKey, variant.Detail) switch
    {
        ("PlaceVariant", { } detail) => detail,
        ("TypedEvent", { } detail) => Get("Variant.TypedEvent", detail),
        _ => Get("Variant." + variant.LabelKey)
    };
}
