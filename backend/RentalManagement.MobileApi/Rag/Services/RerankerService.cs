using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

public class RerankerService(HttpClient httpClient, IOptions<OllamaOptions> options, ILogger<RerankerService> logger)
{
    public async Task<IReadOnlyList<RetrievedChunk>> RerankAsync(string query, IReadOnlyList<RetrievedChunk> candidates, int limit = 4, double threshold = 0.35, CancellationToken cancellationToken = default)
    {
        var ranked = new List<RetrievedChunk>();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(4));
        foreach (var candidate in candidates.Take(Math.Clamp(limit, 1, 4) + 2))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var score = await ScorePairAsync(query, candidate.Chunk, budget.Token);
            cancellationToken.ThrowIfCancellationRequested();
            if (score is null)
                return candidates.Take(Math.Clamp(limit, 1, 15)).ToList();
            if (score >= threshold) ranked.Add(candidate with { Score = score.Value });
        }
        return ranked.OrderByDescending(x => x.Score).ThenBy(x => x.Chunk.Id).Take(Math.Clamp(limit, 1, 15)).ToList();
    }

    private async Task<double?> ScorePairAsync(string query, KnowledgeChunkRecord chunk, CancellationToken cancellationToken)
    {
        // /api/generate requires a generative model; bge-reranker is a cross-encoder, not an Ollama text generator.
        var model = options.Value.Model;
        try
        {
            using var response = await httpClient.PostAsJsonAsync($"{options.Value.BaseUrl.TrimEnd('/')}/api/generate", new
            {
                model,
                stream = false,
                think = false,
                options = new { num_predict = 32, temperature = 0 },
                format = "json",
                prompt = $"Chấm mức liên quan của đoạn nội quy với câu hỏi từ 0 đến 1. Chỉ xuất JSON {{\"score\":0.0}}. Câu hỏi: {query}\nĐoạn: {chunk.HeadingPath}\n{chunk.Content}"
            }, cancellationToken);
            response.EnsureSuccessStatusCode();
            using var body = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: cancellationToken);
            var answer = body?.RootElement.GetProperty("response").GetString();
            using var scoreJson = JsonDocument.Parse(answer ?? "{}");
            return Math.Clamp(scoreJson.RootElement.GetProperty("score").GetDouble(), 0, 1);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Pair reranker unavailable for model {Model}; preserving retrieval rank.", model);
            return null;
        }
    }
}
