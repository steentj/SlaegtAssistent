using FluentAssertions;
using SlaegtsAssistent.App.Services;
using SlaegtsAssistent.App.ViewModels;
using SlaegtsAssistent.Core.FamilyTrees;
using SlaegtsAssistent.Core.Gedcom;
using SlaegtsAssistent.Core.Research;

namespace SlaegtsAssistent.App.Tests;

public sealed class ResearchViewModelTests
{
    [Fact]
    public async Task Forskningsloggen_genåbnes_og_påvirker_næste_opslag_uden_Ollama()
    {
        var workspace = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var gedcom = Path.Combine(workspace, "familie.ged");
            await File.WriteAllTextAsync(gedcom, """
                0 HEAD
                0 @I1@ INDI
                1 NAME Hans /Jensen/
                1 BIRT
                2 DATE 1842
                2 PLAC Rye
                0 TRLR
                """);
            var tree = new GedcomLoader().Load(gedcom);
            var context = new ResearchContext(workspace, tree, new FamilyTreeIndex(tree), "@I1@");
            ResearchViewModel Create() => new(() => context, () => new AppSettings { ResearchLanguageModel = "" },
                _ => { }, new OllamaResearchClient(new OllamaDebugLog()));

            var first = Create();
            first.RefreshContext();
            await first.SuggestCommand.ExecuteAsync(null);
            first.SourceLabel.Should().Contain("dåb");
            first.NextStep.Should().Contain("Kontrollér kildedækningen");
            first.OutcomeIndex = (int)ResearchOutcome.Lost;
            first.Reference = "Arkivoversigt for Rye";
            first.RecordAttemptCommand.Execute(null);

            var reopened = Create();
            reopened.RefreshContext();
            reopened.History.Should().ContainSingle().Which.Should().Contain("Arkivoversigt for Rye");
            await reopened.SuggestCommand.ExecuteAsync(null);
            reopened.SourceLabel.Should().Contain("Folketælling");
            File.ReadAllText(gedcom).Should().Contain("2 DATE 1842");
        }
        finally { Directory.Delete(workspace, recursive: true); }
    }
}
