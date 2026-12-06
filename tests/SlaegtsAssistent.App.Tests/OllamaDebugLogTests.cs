using System.Net;
using System.Net.Http;
using System.Text;
using FluentAssertions;
using SlaegtsAssistent.App.Services;
using SlaegtsAssistent.Core.Research;

namespace SlaegtsAssistent.App.Tests;

public sealed class OllamaDebugLogTests
{
    [Fact]
    public async Task ModelkaldGemmerRåHttpKroppeOgRespektererIndstillingen()
    {
        var handler = new ModelHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:11434") };
        var log = new OllamaDebugLog { IsEnabled = true };
        var client = new OllamaResearchClient(log, http);
        var task = new ResearchTask("I1", "Hans Jensen", ResearchTaskKind.Parents, "Hvem var forældrene?", [],
            [new(ResearchSourceKind.Baptism, "Rye", new(1842, 1842)), new(ResearchSourceKind.Census, "Rye", new(1845, 1845))]);

        var result = await client.SuggestAsync([task], "Find flere aner", "gemma4:12b", "nimble", [], CancellationToken.None);

        result!.Guidance!.FirstStep.Should().Be("Se i kirkebogen.");
        var entries = log.Read();
        entries.Select(entry => entry.Model).Should().Equal("nimble:latest", "nimble:latest", "gemma4:12b");
        entries.Select(entry => (entry.Endpoint, entry.Request, entry.Response!)).Should().Equal(handler.Exchanges);
        entries.Should().OnlyContain(entry => entry.StatusCode == 200 && entry.Error == null);

        handler.FailChat = true;
        var call = () => client.SuggestAsync([task], "Find flere aner", "gemma4:12b", null, [], CancellationToken.None);
        await call.Should().ThrowAsync<HttpRequestException>();
        log.Read().Last().StatusCode.Should().Be(500);
        log.Read().Last().Response.Should().Be(ModelHandler.ErrorResponse);

        log.IsEnabled = false;
        await call.Should().ThrowAsync<HttpRequestException>();
        log.Read().Should().HaveCount(4);
    }

    private sealed class ModelHandler : HttpMessageHandler
    {
        public const string ErrorResponse = """{ "error": "Kaldet mislykkedes" }""";
        public bool FailChat { get; set; }
        public List<(string Endpoint, string Request, string Response)> Exchanges { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/tags")
            {
                return new(HttpStatusCode.OK)
                {
                    Content = Json("""
                        {"models":[{"name":"nimble:latest","size":1},{"name":"gemma4:12b","size":1}]}
                        """),
                };
            }

            var response = path switch
            {
                "/v1/systemone" => """{ "answers": { "valg": { "choice": "k0" } } }""",
                "/api/chat" when FailChat => ErrorResponse,
                "/api/chat" => """
                    { "message": { "content": "{\"firstStep\":\"Se i kirkebogen.\",\"verify\":\"Se datoen.\",\"uncertainty\":\"Dækning ukendt.\"}" } }
                    """,
                _ => throw new InvalidOperationException($"Ukendt sti {path}"),
            };
            Exchanges.Add((path, await request.Content!.ReadAsStringAsync(token), response));
            return new(response == ErrorResponse ? HttpStatusCode.InternalServerError : HttpStatusCode.OK)
            {
                Content = Json(response),
            };
        }

        private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");
    }
}
