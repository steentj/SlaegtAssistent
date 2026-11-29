namespace GedcomChecker.Core;

public sealed class Validator(TimeProvider? clock = null)
{
    public async Task<Analysis> AnalyzeAsync(string path, GedcomVersion version = GedcomVersion.V551,
        CancellationToken cancellationToken = default)
    {
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        return await Task.Run(() => Analyze(bytes, version, cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    public Analysis Analyze(byte[] bytes, GedcomVersion version = GedcomVersion.V551,
        CancellationToken cancellationToken = default)
    {
        var year = (clock ?? TimeProvider.System).GetLocalNow().Year;
        var dataset = Parser.Parse(bytes, version, cancellationToken);
        var pointers = SyntaxRules.Check(dataset, cancellationToken);
        var tree = new Genealogy(dataset, cancellationToken);
        SemanticRules.Check(dataset, tree, pointers, year, cancellationToken);
        var scores = new List<PersonScore>(tree.People.Count);
        foreach (var person in tree.People.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            scores.Add(Completeness.Score(person, dataset, year));
        }
        var advice = Advisor.Build(dataset, tree, cancellationToken);
        dataset.Findings.AddRange(advice.Select(group => group.Finding));
        return new Analysis(dataset.Document, version, tree.People.Count, tree.Families.Count,
            dataset.Findings.OrderBy(finding => finding.Line ?? 0).ThenBy(finding => finding.RuleId, StringComparer.Ordinal).ToArray(),
            advice, scores);
    }
}
