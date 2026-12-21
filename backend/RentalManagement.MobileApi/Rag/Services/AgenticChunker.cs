using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Agentic Chunking: dùng LLM phân nhóm ngữ nghĩa thành các đoạn độc lập có tiêu đề rõ ràng.
/// Tự động fallback về StructureAware nếu LLM không khả dụng, timeout hoặc trả JSON không hợp lệ.
/// </summary>
public class AgenticChunker(
    HttpClient httpClient,
    IOptions<OllamaOptions> ollamaOptions,
    TextChunker fallbackChunker,
    ILogger<AgenticChunker> logger)
{
    private readonly OllamaOptions _ollama = ollamaOptions.Value;

    public async Task<(List<ChunkDraft> Chunks, bool UsedFallback)> ChunkAsync(
        string text,
        int maxTokens = 320,
        double overlapRatio = 0.15,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            return ([], false);

        try
        {
            var baseUrl = _ollama.BaseUrl.TrimEnd('/');
            var prompt = $$"""
                Bạn là bộ phân đoạn tài liệu nội quy nhà trọ cho hệ thống RAG.
                Hãy chia văn bản sau thành các đoạn độc lập theo từng chủ đề/quy định (mỗi đoạn khoảng 100-{{maxTokens}} token, giữ nguyên đầy đủ con số, giờ giấc, mức phạt).
                Chỉ trả về JSON hợp lệ theo đúng mẫu:
                {"chunks":[{"heading":"Tên mục ngắn gọn","content":"Nội dung đầy đủ của mục đó"}]}

                Văn bản:
                {{text}}
                """;

            using var response = await httpClient.PostAsJsonAsync(
                $"{baseUrl}/api/generate",
                new
                {
                    model = _ollama.Model,
                    stream = false,
                    format = "json",
                    prompt
                },
                cancellationToken);

            response.EnsureSuccessStatusCode();

            using var body = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: cancellationToken);
            var rawResponse = body?.RootElement.GetProperty("response").GetString();
            if (string.IsNullOrWhiteSpace(rawResponse))
                return Fallback(text, maxTokens, overlapRatio, "LLM trả về nội dung rỗng.");

            using var parsed = JsonDocument.Parse(rawResponse);
            if (!parsed.RootElement.TryGetProperty("chunks", out var chunksEl) || chunksEl.ValueKind != JsonValueKind.Array)
                return Fallback(text, maxTokens, overlapRatio, "JSON không chứa mảng chunks.");

            var drafts = new List<ChunkDraft>();
            foreach (var item in chunksEl.EnumerateArray())
            {
                var heading = item.TryGetProperty("heading", out var h) ? h.GetString()?.Trim() ?? string.Empty : string.Empty;
                var content = item.TryGetProperty("content", out var c) ? c.GetString()?.Trim() ?? string.Empty : string.Empty;
                if (string.IsNullOrWhiteSpace(content))
                    continue;

                var parent = string.IsNullOrWhiteSpace(heading) ? content : $"{heading}\n{content}";
                drafts.Add(new ChunkDraft
                {
                    ChunkIndex = drafts.Count,
                    HeadingPath = heading,
                    Content = content,
                    ParentContent = parent,
                    TokenEstimate = TextChunker.EstimateTokens(content)
                });
            }

            if (drafts.Count == 0)
                return Fallback(text, maxTokens, overlapRatio, "Không tách được chunk hợp lệ từ phản hồi LLM.");

            return (drafts, false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return Fallback(text, maxTokens, overlapRatio, ex.Message);
        }
    }

    private (List<ChunkDraft>, bool) Fallback(string text, int maxTokens, double overlapRatio, string reason)
    {
        logger.LogWarning("AgenticChunker fallback to StructureAware: {Reason}", reason);
        var fallbackChunks = fallbackChunker.Chunk(text, ChunkStrategies.StructureAware, maxTokens, overlapRatio);
        return (fallbackChunks, true);
    }
}
