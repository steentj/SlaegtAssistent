using System.Diagnostics;
using System.Text;
using FluentAssertions;
using GedcomChecker.Core;
using Xunit;
using Xunit.Abstractions;

namespace GedcomChecker.Tests;

public sealed class ValidatorTests(ITestOutputHelper output)
{
    private static readonly Validator Validator = new(new FixedClock());
    private static string TestFile(string name) => Path.Combine(AppContext.BaseDirectory, "testdata", name);

    [Theory]
    [InlineData("SYN-001", "1 SEX F", "en uformateret linje")]
    [InlineData("SYN-002", "1 SEX F", "03 SEX F")]
    [InlineData("SYN-003", "0 @I2@ INDI", "0 @I1@ INDI")]
    [InlineData("SYN-004", "0 TRLR", "0 @X@ NOTE Slut")]
    [InlineData("SYN-005", "2 FORM LINEAGE-LINKED", "2 FORM")]
    [InlineData("SYN-006", "1 SEX F", "1 MARR")]
    [InlineData("SYN-007", "1 SEX F", "1 SEX F\n1 NOTE\n2 CONT Fortsat")]
    [InlineData("SYN-008", "15 FEB 1972", "31 FEB 1972")]
    [InlineData("SYN-009", "1 SEX F", "1 SEX V")]
    [InlineData("SYN-010", "1 CHAR UTF-8", "1 CHAR ASCII\n2 VERS ÆØÅ")]
    [InlineData("SYN-011", "1 NAME Ada /Birk/", "1 NAME @I2@")]
    [InlineData("SEM-001", "1 HUSB @I2@", "1 HUSB @S1@")]
    [InlineData("SEM-002", "1 WIFE @I1@", "1 WIFE @I2@")]
    [InlineData("SEM-003", "1 WIFE @I1@", "1 WIFE @I1@\n1 CHIL @I1@")]
    [InlineData("SEM-004", "1 SEX F", "1 SEX F\n1 DEAT\n2 DATE 1971")]
    [InlineData("SEM-005", "1 WIFE @I1@", "1 WIFE @I1@\n1 CHIL @I2@")]
    [InlineData("SEM-006", "1 SEX F", "1 SEX F\n1 DEAT\n2 DATE 1968")]
    [InlineData("SEM-007", "23 JUN 1994", "23 JUN 1969")]
    [InlineData("SEM-008", "1 WIFE @I1@", "1 WIFE @VOID@")]
    [InlineData("SEM-009", "1 WIFE @I1@", "1 WIFE @VOID@")]
    [InlineData("SEM-010", "1 WIFE @I1@", "1 WIFE @I2@")]
    [InlineData("SEM-011", "1 SEX F", "1 SEX M")]
    [InlineData("SEM-012", "OLE_AND_YEAR", "1 NAME Ada /Birk/\n1 SEX M\n1 BIRT\n2 DATE 1971")]
    [InlineData("SEM-013", "0 TRLR", "0 @S2@ SOUR\n1 TITL Ubrugt\n0 TRLR")]
    [InlineData("SEM-014", "1 SEX F", "1 SEX F\n1 FAMC @F1@\n1 FAMC @F2@")]
    [InlineData("SEM-015", "15 FEB 1972", "15 FEB 1880")]
    [InlineData("RÅD-001", "RÅD-001", "1 CENS\n2 DATE 1911\n1 RESI\n2 SOUR Folketælling 1911")]
    [InlineData("RÅD-002", "RÅD-002", "1 CHR\n1 BAPM")]
    [InlineData("RÅD-003", "RÅD-003", "1 BURI")]
    [InlineData("RÅD-004", "RÅD-004", "1 CENS\n2 PLAC København\n1 RESI\n2 PLAC Kjøbenhavn, Sokkelund")]
    [InlineData("RÅD-005", "RÅD-005", "1 CENS\n2 DATE ABT 1911\n1 RESI\n2 DATE EST 1921")]
    [InlineData("RÅD-006", "RÅD-006", "1 NOTE Kilde: Kirkebog, side 6.")]
    [InlineData("RÅD-007", "RÅD-007", "1 EVEN\n2 TYPE Konfirmation")]
    [InlineData("RÅD-008", "RÅD-008", "1 OCCU Smed\n1 NOTE Erhverv: landmand.")]
    [InlineData("RÅD-009", "1 NAME Ada /Birk/", "1 NAME Ada Birk")]
    [InlineData("RÅD-010", "3 PAGE 12\n", "")]
    public void RegelFinderFejlenOgLaderKontrolfilenPassere(string rule, string original, string mutation)
    {
        var clean = File.ReadAllText(TestFile("ren.ged"));
        var altered = original switch
        {
            "OLE_AND_YEAR" => clean.Replace("1 NAME Ole /Lund/\n1 SEX M\n1 BIRT\n2 DATE 22 DEC 1970", mutation),
            "1 SEX F" when rule == "SEM-014" => clean.Replace(original, mutation)
                .Replace("0 @S1@ SOUR", "0 @F2@ FAM\n1 CHIL @I1@\n0 @S1@ SOUR"),
            "1 SEX F" when rule == "SEM-006" => clean.Replace(original, mutation)
                .Replace("1 WIFE @I1@", "1 WIFE @I1@\n1 CHIL @I2@"),
            "RÅD-003" => clean.Replace("1 SEX F", "1 SEX F\n" + mutation)
                .Replace("1 SEX M", "1 SEX M\n1 NOTE Han blev begravet på kirkegården."),
            _ when original.StartsWith("RÅD-") => clean.Replace("1 SEX F", "1 SEX F\n" + mutation),
            _ => clean.Replace(original, mutation)
        };
        var findings = Analyze(altered).Findings;
        findings.Should().Contain(finding => finding.RuleId == rule);
        Analyze(clean).Findings.Should().NotContain(finding => finding.RuleId == rule);
    }

    [Fact]
    public async Task EksempelfilerDaekkerAlleReglerOgOriginalenForbliverUaendret()
    {
        var path = TestFile("fejl.ged");
        var before = await File.ReadAllBytesAsync(path);
        var result = await Validator.AnalyzeAsync(path);
        var expected = Enumerable.Range(1, 11).Select(i => $"SYN-{i:000}")
            .Concat(Enumerable.Range(1, 15).Select(i => $"SEM-{i:000}"))
            .Concat(Enumerable.Range(1, 10).Select(i => $"RÅD-{i:000}"));
        result.Findings.Select(finding => finding.RuleId).Distinct().Should().BeEquivalentTo(expected);
        (await File.ReadAllBytesAsync(path)).Should().Equal(before);
        (await Validator.AnalyzeAsync(TestFile("ren.ged"))).Findings.Should().BeEmpty();
        foreach (var finding in result.Findings)
        {
            var da = new Texts();
            var en = new Texts(true);
            da.Message(finding).Should().NotBe(finding.MessageKey);
            en.Message(finding).Should().NotBe(da.Message(finding));
            if (finding.Line is int line)
            {
                finding.ContextLines.Should().HaveCountLessThanOrEqualTo(7);
                finding.ContextLines.Should().ContainSingle(row => row.IsSelected && row.Number == line);
            }
        }
    }

    [Theory]
    [InlineData(GedcomVersion.V55, "GEDCOM 5.5, s. 53 · SEX_VALUE (INDI → SEX)")]
    [InlineData(GedcomVersion.V551, "GEDCOM 5.5.1, s. 61 · SEX_VALUE (INDI → SEX)")]
    [InlineData(GedcomVersion.V70, "GEDCOM 7.0.18, s. 88 · g7:SEX (INDI → SEX)")]
    public void FejlHenviserTilDenValgteStandardsVaerdiliste(GedcomVersion version, string expected)
    {
        var result = Analyze("0 HEAD\n0 @I1@ INDI\n1 SEX V\n0 TRLR\n", version);
        var finding = result.Findings.Should().ContainSingle(item => item.RuleId == "SYN-009").Subject;
        var texts = new Texts();

        texts.StandardReference(finding).Should().Be(expected);
        ReportWriter.Report(result, "test.ged", ExportFormat.Markdown, texts).Should().Contain(expected);
        using var json = System.Text.Json.JsonDocument.Parse(ReportWriter.Report(result, "test.ged", ExportFormat.Json, texts));
        json.RootElement.GetProperty("Findings").EnumerateArray()
            .Single(item => item.GetProperty("RuleId").GetString() == "SYN-009")
            .GetProperty("StandardReference").GetString().Should().Be(expected);
    }

    [Fact]
    public void ValidatorensDatakontrolFaarEgetRegelgrundlag()
    {
        var result = Analyze("0 HEAD\n0 @I1@ INDI\n1 BIRT\n2 DATE 1950\n1 DEAT\n2 DATE 1949\n0 TRLR\n");
        var finding = result.Findings.Should().ContainSingle(item => item.RuleId == "SEM-004").Subject;

        new Texts().StandardReference(finding).Should().StartWith("Validatorens egen datakontrol.");
    }

    [Fact]
    public void Gedcom7TilladerPosterUdenIdNaarIngenHenviserTilDem()
    {
        var result = Analyze("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 INDI\n1 NAME Jens /Jensen/\n0 TRLR\n", GedcomVersion.V70);

        result.Findings.Should().NotContain(item => item.Category == Category.Syntax);
    }

    [Fact]
    public void VersionerneBehandlerDeresEgneStrukturer()
    {
        var old = File.ReadAllText(TestFile("ren.ged")).Replace("5.5.1", "5.5").Replace("UTF-8", "ASCII").Replace("prøve", "prove");
        Analyze(old, GedcomVersion.V55).Findings.Should().BeEmpty();
        Analyze(old.Replace("1 SEX F", "1 SEX F\n1 FACT Test"), GedcomVersion.V55).Findings
            .Should().Contain(finding => finding.RuleId == "SYN-006");
        var modern = File.ReadAllText(TestFile("ren.ged")).Replace("5.5.1", "7.0")
            .Replace("2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n", "");
        Analyze(modern, GedcomVersion.V70).Findings.Should().BeEmpty();
        Analyze(modern.Replace("1 SEX F", "1 SEX X\n1 NOTE\n2 CONT Uden indledning"), GedcomVersion.V70)
            .Findings.Should().NotContain(finding => finding.Category == Category.Syntax);
    }

    [Theory]
    [InlineData("5.5", GedcomVersion.V55)]
    [InlineData("5.5.1", GedcomVersion.V551)]
    [InlineData("7.0", GedcomVersion.V70)]
    [InlineData("7.0.18", GedcomVersion.V70)]
    [InlineData("6.0", GedcomVersion.V551)]
    [InlineData(null, GedcomVersion.V551)]
    public void AutomatiskProfilBrugerVersionsfeltetUnderGedc(string? version, GedcomVersion expected)
    {
        var versionLine = version is null ? "" : $"2 VERS {version}\n";
        var longNote = new string('x', 260);
        var text = $"0 HEAD\n1 SOUR TEST\n2 VERS 5.5.1\n1 GEDC\n{versionLine}0 @I1@ INDI\n1 NOTE {longNote}\n0 TRLR\n";
        var result = Validator.Analyze(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray());

        result.Version.Should().Be(expected);
        result.Document.DeclaredVersion.Should().Be(version);
        result.Findings.Any(finding => finding.MessageKey == "SYN-003.Length").Should().Be(expected != GedcomVersion.V70);
        if (expected == GedcomVersion.V70)
            result.Findings.Should().NotContain(finding => finding.MessageKey == "SYN-005.Version");
    }

    [Fact]
    public void EksplicitProfilKanOverskriveDeklarationen()
    {
        var data = Encoding.UTF8.GetBytes("0 HEAD\n1 GEDC\n2 VERS 7.0.18\n0 TRLR\n");
        var result = Validator.Analyze(data, GedcomVersion.V55);

        result.Version.Should().Be(GedcomVersion.V55);
        result.Document.DeclaredVersion.Should().Be("7.0.18");
        result.Findings.Should().Contain(finding => finding.MessageKey == "SYN-005.Version");
    }

    [Theory]
    [InlineData("ABT 1879")]
    [InlineData("BET JAN 1890 AND 2 FEB 1891")]
    [InlineData("FROM 1800 TO 1900")]
    [InlineData("BEF 1902")]
    [InlineData("TO APR 1900")]
    [InlineData("@#DJULIAN@ 29 FEB 1900")]
    [InlineData("INT 1801 (Folketælling)")]
    public void UnderstoetterDelviseOgUsikreDatoer(string date)
    {
        var gedcom = File.ReadAllText(TestFile("ren.ged")).Replace("15 FEB 1972", date);
        Analyze(gedcom).Findings.Should().NotContain(finding => finding.RuleId == "SYN-008");
    }

    [Fact]
    public void UsikreDatoerGiverIkkeFalskeKronologifejl()
    {
        var gedcom = File.ReadAllText(TestFile("ren.ged")).Replace("1 SEX F", "1 SEX F\n1 DEAT\n2 DATE ABT 1971");
        Analyze(gedcom).Findings.Should().NotContain(finding => finding.RuleId == "SEM-004");
    }

    [Fact]
    public void LæserDanskeSpecialtegnFraAnselOgAnsi()
    {
        const string header = "0 HEAD\n1 CHAR {0}\n0 @I1@ INDI\n1 NAME ";
        var tail = Encoding.ASCII.GetBytes("rhus /Test/\n0 TRLR");
        var ansel = Encoding.ASCII.GetBytes(string.Format(header, "ANSEL")).Concat(new byte[] { 0xEA, 0x41 }).Concat(tail);
        var ansi = Encoding.ASCII.GetBytes(string.Format(header, "ANSI")).Concat(new byte[] { 0xC5 }).Concat(tail);

        foreach (var bytes in new[] { ansel, ansi })
        {
            var result = Validator.Analyze(bytes.ToArray());
            result.People.Should().ContainSingle().Which.Name.Should().Be("Århus Test");
            result.Findings.Should().Contain(finding => finding.RuleId == "SYN-010" && finding.Severity == Severity.Warning);
        }
    }

    [Fact]
    public void ScoreAfhængerAfRelevansOgKunCiteredeFakta()
    {
        var result = Analyze(File.ReadAllText(TestFile("ren.ged")));
        var person = result.People[0];
        person.Parts.Should().NotContain(part => part.Category == ScoreCategory.Death || part.Category == ScoreCategory.Probate);
        person.Parts.Single(part => part.Category == ScoreCategory.Sources).Fraction.Should().Be(0.25);
        person.Calculate(new HashSet<ScoreCategory> { ScoreCategory.Identity, ScoreCategory.Birth }).Should().Be(100);
        person.Calculate(new HashSet<ScoreCategory>()).Should().BeNull();

        var uncited = File.ReadAllText(TestFile("ren.ged")).Replace("2 SOUR @S1@\n3 PAGE 12", "1 SOUR @S1@\n2 PAGE 12");
        Analyze(uncited).People[0].Parts.Single(part => part.Category == ScoreCategory.Sources).Fraction.Should().Be(0);
    }

    [Fact]
    public void HuskelistenRespektererBrugerensValgOgStrenghed()
    {
        var analysis = Analyze(File.ReadAllText(TestFile("fejl.ged")));
        var census = analysis.Advice.Single(group => group.Finding.RuleId == "RÅD-001");
        census.Recommended.LabelKey.Should().Be("CENS");
        census.IsVisible(Strictness.Pedantic).Should().BeTrue();
        census.IsVisible(Strictness.Normal).Should().BeFalse();
        var chosen = census.Variants.Single(variant => variant.LabelKey == "CensusEvent");
        var checklist = ReportWriter.Checklist([census], new Dictionary<AdvisorGroup, AdvisorVariant> { [census] = chosen },
            ExportFormat.Csv, new Texts());
        checklist.Should().Contain("EVEN + TYPE").And.Contain("RÅD-001").And.Contain("1 CENS").And.NotContain("1 EVEN");
        ReportWriter.Report(analysis, "fejl.ged", ExportFormat.Json, new Texts(true))
            .Should().Contain("RecordXref").And.Contain("RuleId");
    }

    [Fact]
    public async Task EksportKanIkkeOverskriveEnOriginalfil()
    {
        var original = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".ged");
        try
        {
            await File.WriteAllTextAsync(original, "GEDCOM");
            Func<Task> save = () => ReportWriter.SaveNewAsync(original, "Rapport");
            await save.Should().ThrowAsync<IOException>();
            (await File.ReadAllTextAsync(original)).Should().Be("GEDCOM");
        }
        finally
        {
            File.Delete(original);
        }
    }

    [Fact]
    public void HåndtererTommeOgUfuldstændigeFiler()
    {
        Analyze("").Findings.Should().Contain(finding => finding.RuleId == "SYN-004" && finding.Line == null);
        var broken = Analyze("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n???\n0 @I1@ INDI\n1 NAME Ada /Birk/\n0 TRLR");
        broken.People.Should().ContainSingle();
        broken.Findings.Should().Contain(finding => finding.RuleId == "SYN-001" && finding.Line == 4);
    }

    [Fact]
    public async Task AnalysererHundredeTusindePersonerPåUnderTiSekunder()
    {
        var builder = new StringBuilder("0 HEAD\n1 SOUR TEST\n1 SUBM @U1@\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 @U1@ SUBM\n1 NAME Test\n");
        for (var i = 0; i < 100_000; i++)
            builder.Append($"0 @I{i}@ INDI\n1 NAME Person{i} /Prøve/\n1 SEX U\n1 BIRT\n2 DATE 1900\n1 FAMS @F{i / 2}@\n");
        for (var i = 0; i < 50_000; i++)
            builder.Append($"0 @F{i}@ FAM\n1 HUSB @I{i * 2}@\n1 WIFE @I{i * 2 + 1}@\n");
        builder.Append("0 TRLR\n");

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".ged");
        try
        {
            await File.WriteAllTextAsync(path, builder.ToString());
            var stopwatch = Stopwatch.StartNew();
            var result = await Validator.AnalyzeAsync(path);
            stopwatch.Stop();
            output.WriteLine($"100.000 personer og 50.000 familier læst og analyseret på {stopwatch.Elapsed.TotalSeconds:F2} sekunder.");
            result.PersonCount.Should().Be(100_000);
            result.FamilyCount.Should().Be(50_000);
            result.Findings.Should().NotContain(finding => finding.Severity == Severity.Error);
            stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static Analysis Analyze(string text, GedcomVersion version = GedcomVersion.V551) =>
        Validator.Analyze(Encoding.UTF8.GetBytes(text), version);

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    }
}
