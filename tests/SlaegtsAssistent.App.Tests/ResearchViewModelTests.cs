using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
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
    public async Task Nimble_får_den_nærmeste_afgrænsede_generation_og_kortet_forklarer_når_den_må_vente()
    {
        var workspace = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var gedcom = Path.Combine(workspace, "familie.ged");
            await File.WriteAllTextAsync(gedcom, """
                0 HEAD
                0 @I1@ INDI
                1 NAME Anna /Jensen/
                0 @I2@ INDI
                1 NAME Poul /Jensen/
                0 @I3@ INDI
                1 NAME Marie /Jensen/
                0 @I9@ INDI
                1 NAME Jens /Jensen/
                1 BIRT
                2 DATE 1842
                2 PLAC Rye
                0 @I4@ INDI
                1 NAME Katrine /Jensen/
                0 @I5@ INDI
                1 NAME Ellen /Jensen/
                0 @I6@ INDI
                1 NAME Ole /Jensen/
                0 @I0@ INDI
                1 NAME Hans /Jensen/
                1 BIRT
                2 DATE 1814
                2 PLAC Viby
                0 @F1@ FAM
                1 HUSB @I2@
                1 WIFE @I3@
                1 CHIL @I1@
                0 @F2@ FAM
                1 HUSB @I9@
                1 WIFE @I4@
                1 CHIL @I2@
                0 @F3@ FAM
                1 HUSB @I6@
                1 WIFE @I5@
                1 CHIL @I3@
                0 @F4@ FAM
                1 HUSB @I0@
                1 CHIL @I9@
                0 TRLR
                """);
            var tree = new GedcomLoader().Load(gedcom);
            var context = new ResearchContext(workspace, tree, new FamilyTreeIndex(tree), "@I1@");
            var handler = new DecisionHandler();
            using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:11434") };
            var settings = new AppSettings { UseResearchDecisionModel = true };
            var viewModel = new ResearchViewModel(() => context, () => settings, _ => { },
                new OllamaResearchClient(new OllamaDebugLog(), http));
            viewModel.RefreshContext();

            await viewModel.SuggestCommand.ExecuteAsync(null);

            handler.Candidates.Should().ContainSingle().Which.Should().Contain("Jens Jensen (@I9@)")
                .And.Contain("generation 3");
            viewModel.HasSuggestion.Should().BeTrue();
            viewModel.Status.Should().Contain("Beslutningsmodellen fandt ikke et oplagt opslag");
            viewModel.PriorityReason.Should().Contain("oldeforælder");

            var history = new ResearchLogStore();
            history.Append(workspace, new("@I9@", new(ResearchSourceKind.Baptism, "Rye", new(1842, 1844)),
                ResearchOutcome.Lost, null, DateTimeOffset.UnixEpoch));
            history.Append(workspace, new("@I9@", new(ResearchSourceKind.Census, "Rye", new(1842, 1857)),
                ResearchOutcome.NoResult, null, DateTimeOffset.UnixEpoch));
            settings.ResearchLanguageModel = "";

            await viewModel.SuggestCommand.ExecuteAsync(null);

            viewModel.Heading.Should().StartWith("Hans Jensen");
            viewModel.PriorityReason.Should().Contain("tipoldeforælder").And.Contain("Jens Jensen")
                .And.Contain("afgrænsede opslag er udtømte");
        }
        finally { Directory.Delete(workspace, recursive: true); }
    }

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

    private sealed class DecisionHandler : HttpMessageHandler
    {
        public string[] Candidates { get; private set; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var body = """{"models":[{"name":"nimble:latest","size":1},{"name":"gemma4:12b","size":1}]}""";
            if (request.RequestUri!.AbsolutePath == "/v1/systemone")
            {
                using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
                Candidates = payload.RootElement.GetProperty("state").EnumerateArray()
                    .Select(item => item.GetString()!).ToArray();
                body = """{"answers":{"valg":{"choice":"utilstraekkeligt"}}}""";
            }
            return new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
