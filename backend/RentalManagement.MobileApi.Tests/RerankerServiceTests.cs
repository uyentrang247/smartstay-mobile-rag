using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;

namespace RentalManagement.MobileApi.Tests;

public class RerankerServiceTests
{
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
