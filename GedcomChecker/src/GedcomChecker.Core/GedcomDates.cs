using System.Globalization;
using System.Text.RegularExpressions;

namespace GedcomChecker.Core;

internal readonly record struct DateSpan(int? Year, DateOnly? Earliest, DateOnly? Latest);

internal static partial class GedcomDates
{
    private static readonly string[] Gregorian = "JAN FEB MAR APR MAY JUN JUL AUG SEP OCT NOV DEC".Split(' ');
    private static readonly string[] Hebrew = "TSH CSH KSL TVT SHV ADR ADS NSN IYR SVN TMZ AAV ELL".Split(' ');
    private static readonly string[] French = "VEND BRUM FRIM NIVO PLUV VENT GERM FLOR PRAI MESS THER FRUC COMP".Split(' ');

    internal static bool IsValid(string value, GedcomVersion version) => TryRead(value, version, out _);

    internal static DateSpan Read(string? value, GedcomVersion version) =>
        value is not null && TryRead(value, version, out var span) ? span : default;

    private static bool TryRead(string value, GedcomVersion version, out DateSpan result)
    {
        result = default;
        if (value.Length == 0)
            return version == GedcomVersion.V70;

        if (version != GedcomVersion.V70)
        {
            if (value.StartsWith('(') && value.EndsWith(')'))
                return value.Length > 2;
            if (value.StartsWith("INT ", StringComparison.Ordinal))
            {
                var phrase = value.IndexOf(" (", StringComparison.Ordinal);
                return phrase > 4 && value.EndsWith(')') && ReadSimple(value[4..phrase], version, out result);
            }
        }

        if (value.All(char.IsAsciiDigit) && ParseNumber(value, out var simpleYear))
            return GregorianSpan(simpleYear, 0, 0, false, out result);

        var space = value.IndexOf(' ');
        if (space < 0)
            return ReadSimple(value, version, out result);

        var prefix = value[..space];
        if (prefix is "BET" or "FROM")
        {
            var delimiter = prefix == "BET" ? " AND " : " TO ";
            var separator = value.IndexOf(delimiter, space, StringComparison.Ordinal);
            if (separator < 0)
            {
                if (prefix == "BET" || !ReadSimple(value[(space + 1)..], version, out var start))
                    return false;
                result = new DateSpan(null, start.Earliest, null);
                return true;
            }

            if (!ReadSimple(value[(space + 1)..separator], version, out var first) ||
                !ReadSimple(value[(separator + delimiter.Length)..], version, out var last) ||
                first.Earliest > last.Latest)
                return false;

            result = new DateSpan(first.Year == last.Year ? first.Year : null, first.Earliest, last.Latest);
            return true;
        }

        if (prefix is "ABT" or "CAL" or "EST" or "BEF" or "AFT" or "TO")
        {
            if (!ReadSimple(value[(space + 1)..], version, out var span))
                return false;
            result = prefix switch
            {
                "BEF" => new DateSpan(null, null, ShiftDays(span.Latest, -1)),
                "TO" => new DateSpan(null, null, span.Latest),
                "AFT" => new DateSpan(null, ShiftDays(span.Earliest, 1), null),
                _ => new DateSpan(span.Year, ShiftYear(span.Earliest, -1), ShiftYear(span.Latest, 1))
            };
            return true;
        }

        return ReadSimple(value, version, out result);
    }

    private static bool ReadSimple(string value, GedcomVersion version, out DateSpan result)
    {
        result = default;
        var match = (version == GedcomVersion.V70 ? Modern() : Legacy()).Match(value);
        if (!match.Success || !ParseNumber(match.Groups["year"].Value, out var year) || year < 1)
            return false;

        var day = 0;
        if (match.Groups["day"].Success && (!ParseNumber(match.Groups["day"].Value, out day) || day < 1))
            return false;

        var calendar = match.Groups["calendar"].Value;
        var monthText = match.Groups["month"].Value;
        var months = calendar switch
        {
            "DHEBREW" or "HEBREW" => Hebrew,
            "DFRENCH R" or "FRENCH_R" => French,
            _ => Gregorian
        };

        var month = monthText.Length == 0 ? 0 : Array.IndexOf(months, monthText) + 1;
        if (calendar.StartsWith('_'))
            return day <= 9999;
        if ((monthText.Length > 0 && month == 0) || (day > 0 && month == 0))
            return false;

        var commonEra = !match.Groups["era"].Success && !match.Groups["dual"].Success;
        if (calendar is "" or "DGREGORIAN" or "GREGORIAN")
            return GregorianSpan(year, month, day, !commonEra, out result);

        var maxDay = calendar switch
        {
            "DFRENCH R" or "FRENCH_R" => month == 13 ? 6 : 30,
            "DHEBREW" or "HEBREW" => 30,
            "DJULIAN" or "JULIAN" => month switch
            {
                2 => year % 4 == 0 ? 29 : 28,
                4 or 6 or 9 or 11 => 30,
                _ => 31
            },
            _ => 31
        };
        return day <= maxDay;
    }

    private static bool GregorianSpan(int year, int month, int day, bool uncertainCalendar, out DateSpan result)
    {
        result = default;
        if (year is < 1 or > 9999 || day > 31 ||
            (day > 0 && day > DateTime.DaysInMonth(year, month)))
            return false;
        if (uncertainCalendar)
            return true;
        var firstMonth = month == 0 ? 1 : month;
        var lastMonth = month == 0 ? 12 : month;
        result = new DateSpan(year, new DateOnly(year, firstMonth, day == 0 ? 1 : day),
            new DateOnly(year, lastMonth, day == 0 ? DateTime.DaysInMonth(year, lastMonth) : day));
        return true;
    }

    private static bool ParseNumber(string value, out int number) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number);

    private static DateOnly? ShiftYear(DateOnly? date, int amount) =>
        date is { } value && value.Year + amount is >= 1 and <= 9999 ? value.AddYears(amount) : null;

    private static DateOnly? ShiftDays(DateOnly? date, int amount) =>
        date is { } value && value.DayNumber + amount >= 0 && value.DayNumber + amount <= DateOnly.MaxValue.DayNumber
            ? value.AddDays(amount) : null;

    [GeneratedRegex(@"^(?:@#(?<calendar>DGREGORIAN|DJULIAN|DHEBREW|DFRENCH R|DROMAN|DUNKNOWN)@ ?)?(?:(?:(?<day>[0-9]{1,2}) )?(?<month>[A-Z]{3,4}) )?(?<year>[0-9]{1,4})(?<dual>/[0-9]{2})?(?: (?<era>B\.C\.))?$", RegexOptions.CultureInvariant)]
    private static partial Regex Legacy();

    [GeneratedRegex(@"^(?:(?<calendar>GREGORIAN|JULIAN|HEBREW|FRENCH_R|_[A-Z0-9_]+) )?(?:(?:(?<day>[0-9]{1,2}) )?(?<month>[A-Z_][A-Z0-9_]*) )?(?<year>[0-9]{1,4})(?: (?<era>BCE|_[A-Z0-9_]+))?$", RegexOptions.CultureInvariant)]
    private static partial Regex Modern();
}
