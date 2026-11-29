namespace GedcomChecker.Core;

public static class GedcomVersions
{
    public static string Name(GedcomVersion version) => version switch
    {
        GedcomVersion.V55 => "5.5", GedcomVersion.V70 => "7.0", _ => "5.5.1"
    };

    public static GedcomVersion? FromDeclaration(string? declaration) => declaration switch
    {
        "5.5" => GedcomVersion.V55,
        "5.5.1" => GedcomVersion.V551,
        "7.0" => GedcomVersion.V70,
        { Length: > 4 } value when value.StartsWith("7.0.", StringComparison.Ordinal) &&
            value[4..].All(char.IsAsciiDigit) => GedcomVersion.V70,
        _ => null
    };
}
