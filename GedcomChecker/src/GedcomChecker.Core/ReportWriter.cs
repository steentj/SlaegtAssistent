using System.Text;
using System.Text.Json;

namespace GedcomChecker.Core;

public static class ReportWriter
{
    public static string Report(Analysis analysis, string fileName, ExportFormat format, Texts texts)
    {
        if (format == ExportFormat.Json)
        {
            var report = new
            {
                FileName = fileName,
                analysis.Document.Encoding,
                GedcomVersion = GedcomVersions.Name(analysis.Version),
                Findings = analysis.Findings.Select(finding => new
                {
                    finding.RuleId,
                    Category = finding.Category.ToString(),
                    Severity = finding.Severity.ToString(),
                    finding.Line,
                    finding.RecordXref,
                    Message = texts.Message(finding),
                    StandardReference = texts.StandardReference(finding)
                })
            };
            return JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        }

        var result = new StringBuilder().Append("# ").AppendLine(texts.Get("ReportTitle"))
            .AppendLine().AppendLine(Markdown(fileName)).AppendLine();
        Table(result, texts.Get("Rule"), texts.Get("Severity"), texts.Get("Check"), texts.Get("Line"),
            texts.Get("Record"), texts.Get("Message"), texts.Get("StandardReference"));
        foreach (var finding in analysis.Findings)
            MarkdownRow(result, finding.RuleId, texts.Get(finding.Severity.ToString()),
                texts.Get(finding.Category.ToString()), finding.Line?.ToString(texts.Culture) ?? "",
                finding.RecordXref ?? "", texts.Message(finding), texts.StandardReference(finding) ?? "");
        return result.ToString();
    }

    public static string Checklist(IEnumerable<AdvisorGroup> groups,
        IReadOnlyDictionary<AdvisorGroup, AdvisorVariant> choices, ExportFormat format, Texts texts)
    {
        var result = new StringBuilder();
        var headings = new[] { texts.Get("Person"), texts.Get("Record"), texts.Get("Line"), texts.Get("Rule"),
            texts.Get("Variant"), texts.Get("Recommendation"), texts.Get("Example") };
        if (format == ExportFormat.Csv)
            CsvRow(headings);
        else
        {
            result.Append("# ").AppendLine(texts.Get("Checklist")).AppendLine();
            Table(result, headings);
        }

        var rows = from advice in groups
                   let chosen = choices.GetValueOrDefault(advice, advice.Recommended)
                   from variant in advice.Variants
                   where variant != chosen
                   from record in variant.Records
                   orderby record.Name, record.Xref, record.Line
                   select new[] { record.Name, record.Xref ?? "", record.Line.ToString(texts.Culture), advice.Finding.RuleId,
                       texts.Variant(variant), texts.Variant(chosen), record.Example };
        foreach (var row in rows)
        {
            if (format == ExportFormat.Csv)
                CsvRow(row);
            else
                MarkdownRow(result, row);
        }

        return result.ToString();

        void CsvRow(string[] row) => result.AppendJoin(',', row.Select(Csv)).AppendLine();
    }

    public static async Task SaveNewAsync(string path, string content)
    {
        var fullPath = Path.GetFullPath(path);
        var temporary = Path.Combine(Path.GetDirectoryName(fullPath)!, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllTextAsync(temporary, content, new UTF8Encoding(false)).ConfigureAwait(false);
            try
            {
                File.Move(temporary, fullPath, overwrite: false);
            }
            catch (IOException exception) when (IsDestinationCollision(exception))
            {
                throw new ExportDestinationExistsException(exception);
            }
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static bool IsDestinationCollision(IOException exception) => OperatingSystem.IsWindows()
        ? exception.HResult is unchecked((int)0x80070050) or unchecked((int)0x800700B7)
        : exception.HResult == 17; // EEXIST

    private static void Table(StringBuilder builder, params string[] headings)
    {
        MarkdownRow(builder, headings);
        MarkdownRow(builder, headings.Select(_ => "---").ToArray());
    }

    private static void MarkdownRow(StringBuilder builder, params string[] cells) =>
        builder.Append("| ").AppendJoin(" | ", cells.Select(Markdown)).AppendLine(" |");

    private static string Markdown(string value) => value
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\\", "\\\\")
        .Replace("|", "\\|").Replace("`", "\\`").Replace("[", "\\[").Replace("]", "\\]")
        .Replace("\r", " ").Replace("\n", " ");

    private static string Csv(string value)
    {
        if (value.TrimStart().StartsWithAny('=', '+', '-', '@') || value.StartsWith('\t') || value.StartsWith('\r'))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static bool StartsWithAny(this string value, params char[] characters) =>
        value.Length > 0 && characters.Contains(value[0]);
}


public sealed class ExportDestinationExistsException : IOException
{
    internal ExportDestinationExistsException(IOException innerException)
        : base("Eksportdestinationen findes allerede.", innerException)
    {
    }
}
