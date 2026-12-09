using FluentAssertions;
using SlaegtsAssistent.App.ViewModels;

namespace SlaegtsAssistent.App.Tests;

public sealed class GedcomHelpViewModelTests
{
    [Fact]
    public void VejledningenÅbnerMedKomGodtIGangOgViserAlleEmner()
    {
        var viewModel = new GedcomHelpViewModel();

        viewModel.SelectedTopic!.Title.Should().Be("Kom godt i gang");
        viewModel.Topics.Select(topic => topic.Title).Should().Equal("Kom godt i gang", "Graf", "Editor",
            "Versionsstyring og sikkerhedskopiering", "Forhåndsvisning", "Forskning", "GEDCOM-kontrol",
            "Eksport og udskrift", "Indstillinger", "Opsæt lokal AI", "GEDCOM-reference");
        foreach (var topic in viewModel.Topics)
        {
            viewModel.SelectedTopic = topic;
            viewModel.PreviewHtml.Should().Contain("<h1").And.Contain(
                topic.Title == "GEDCOM-reference" ? "slægtsforskningens digitale fællessprog" : topic.Title);
        }

        viewModel.PreviewHtml.Should().Contain("0 @I1@ INDI").And.Contain("CREA")
            .And.Contain("https://gedcom.io/specifications/").And.Contain("<table>").And.Contain("<pre>");
        viewModel.SelectedTopic = viewModel.Topics.Single(topic => topic.Title == "Opsæt lokal AI");
        viewModel.PreviewHtml.Should().Contain("ollama pull gemma4:12b").And.Contain("ollama list")
            .And.Contain("ollama pull nimble:latest").And.Contain("uden AI");
    }
}
