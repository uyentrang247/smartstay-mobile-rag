using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;

namespace RentalManagement.MobileApi.Tests;

public class RagEvaluationTests
{
    private static RagEvaluationService CreateService()
    {
        var textChunker = new TextChunker();
        var offlineHandler = new StubHttpMessageHandler(_ => throw new HttpRequestException("offline"));
        var agenticChunker = new AgenticChunker(
            new HttpClient(offlineHandler),
            Options.Create(new OllamaOptions()),
            textChunker,
            NullLogger<AgenticChunker>.Instance);
        var embedder = new StubOfflineEmbeddingClient();
        var reranker = new RerankerService(
            new HttpClient(offlineHandler),
            Options.Create(new OllamaOptions()),
            NullLogger<RerankerService>.Instance);

        return new RagEvaluationService(
            textChunker,
            agenticChunker,
            embedder,
            reranker,
            new QueryRouter(),
            new AnswerVerifier(),
            Options.Create(new RagOptions()),
            NullLogger<RagEvaluationService>.Instance);
    }

    [Fact]
    public void GoldenDataset_Has36Questions_Covers3Landlords_AndAllCategories()
    {
        var service = CreateService();
        var summary = service.GetDatasetSummary();

        Assert.True(summary.TotalQuestions >= 30);
        Assert.Equal(36, summary.TotalQuestions);
        Assert.Equal(3, summary.ByLandlord.Count);
        Assert.Contains("an", summary.ByLandlord.Keys);
        Assert.Contains("binh", summary.ByLandlord.Keys);
        Assert.Contains("chi", summary.ByLandlord.Keys);

        foreach (var category in new[] { "clear", "elliptical", "teencode", "verbose", "bilingual", "out_of_scope", "injection" })
            Assert.True(summary.ByCategory.GetValueOrDefault(category) > 0, $"Missing category: {category}");
    }

    [Fact]
    public void RetrievalMetrics_ComputeExactExpectedValues()
    {
        var flags = new[] { false, true, false, true, false };

        Assert.Equal(1.0, RagEvaluationService.ComputeRecallAtK(flags, 3));
        Assert.Equal(1.0 / 3.0, RagEvaluationService.ComputePrecisionAtK(flags, 3), 6);
        Assert.Equal(0.5, RagEvaluationService.ComputeMrr(flags), 6);

        var ideal = new[] { true, true, false, false, false };
        Assert.Equal(1.0, RagEvaluationService.ComputeNdcgAtK(ideal, 5), 6);
        Assert.Equal(0.0, RagEvaluationService.ComputeNdcgAtK([false, false, false], 5), 6);
        Assert.InRange(RagEvaluationService.ComputeNdcgAtK(flags, 5), 0.5, 0.99);
    }

    [Fact]
    public async Task RunBenchmark_ExecutesControlledComparison_AndProducesValidMetrics()
    {
        var service = CreateService();
        var tempBefore = Directory.GetFiles(Path.GetTempPath(), "smartstay_eval_*.db").Length;

        var report = await service.RunBenchmarkAsync(new EvaluationRequest
        {
            Strategies = [ChunkStrategies.FixedSize, ChunkStrategies.Recursive, ChunkStrategies.StructureAware],
            CompareReranking = true,
            TopK = 4,
            IncludePerQuestionDetails = true
        });

        Assert.Equal(36, report.DatasetSize);
        Assert.Equal(6, report.Runs.Count); // 3 strategies x 2 rerank modes

        foreach (var run in report.Runs)
        {
            Assert.True(run.ChunkCount > 0);
            Assert.Equal(36, run.TotalQuestions);
            Assert.Equal(36, run.Details.Count);
            Assert.InRange(run.Retrieval.RecallAt3, 0, 1);
            Assert.InRange(run.Retrieval.RecallAt5, 0, 1);
            Assert.InRange(run.Retrieval.PrecisionAt3, 0, 1);
            Assert.InRange(run.Retrieval.Mrr, 0, 1);
            Assert.InRange(run.Retrieval.NdcgAt5, 0, 1);
            Assert.InRange(run.Generation.Correctness, 0, 1);
            Assert.InRange(run.Generation.Faithfulness, 0, 1);
            Assert.InRange(run.Generation.Relevance, 0, 1);
            Assert.Equal(1.0, run.Generation.RefusalRate);
        }

        // Xác nhận DB tạm đã được dọn sạch
        var tempAfter = Directory.GetFiles(Path.GetTempPath(), "smartstay_eval_*.db").Length;
        Assert.Equal(tempBefore, tempAfter);
    }

    private sealed class StubOfflineEmbeddingClient : IEmbeddingClient
    {
        public string ModelName => "bge-m3";
        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) =>
            Task.FromResult<float[]?>(null);
        public Task<IReadOnlyList<float[]?>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<float[]?>>(texts.Select(_ => (float[]?)null).ToList());
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
