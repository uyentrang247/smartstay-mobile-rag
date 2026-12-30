using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;

namespace RentalManagement.MobileApi.Tests;

public class RerankerServiceTests
{
    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<bool> ThinkingFlags { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            ThinkingFlags.Add(body.RootElement.GetProperty("think").GetBoolean());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"response":"{\"score\":0.9}"}""", Encoding.UTF8, "application/json")
            };
        }
    }

    [Fact]
    public async Task Rerank_LimitsModelRequestsAndDisablesThinking()
    {
        using var handler = new RecordingHandler();
        using var client = new HttpClient(handler);
        var service = new RerankerService(client, Options.Create(new OllamaOptions()), NullLogger<RerankerService>.Instance);
        var candidates = Enumerable.Range(1, 15)
            .Select(id => new RetrievedChunk(new KnowledgeChunkRecord { Id = id }, 0.03))
            .ToArray();

        var ranked = await service.RerankAsync("giờ cổng", candidates);

        Assert.Equal(4, ranked.Count);
        Assert.InRange(handler.ThinkingFlags.Count, 4, 6);
        Assert.All(handler.ThinkingFlags, flag => Assert.False(flag));
    }

    private sealed class FailHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
    }

    [Fact]
    public async Task UnavailableModel_PreservesRetrievalOrder()
    {
        var service = new RerankerService(new HttpClient(new FailHandler()), Options.Create(new OllamaOptions()), NullLogger<RerankerService>.Instance);
        var candidates = new[]
        {
            new RetrievedChunk(new KnowledgeChunkRecord { Id = 9 }, 0.032),
            new RetrievedChunk(new KnowledgeChunkRecord { Id = 2 }, 0.020)
        };
        var ranked = await service.RerankAsync("giờ cổng", candidates);
        Assert.Equal(new long[] { 9, 2 }, ranked.Select(x => x.Chunk.Id));
    }
}
