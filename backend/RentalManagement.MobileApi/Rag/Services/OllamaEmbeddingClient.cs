using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Client gọi Ollama embedding (mặc định bge-m3), tự động chuẩn hóa L2 vector
/// và fallback an toàn giữa /api/embed và /api/embeddings.
/// </summary>
public class OllamaEmbeddingClient(
    HttpClient httpClient,
    IOptions<OllamaOptions> options,
    ILogger<OllamaEmbeddingClient> logger) : IEmbeddingClient
{
    private readonly OllamaOptions _options = options.Value;

    public string ModelName => string.IsNullOrWhiteSpace(_options.EmbeddingModel)
        ? "bge-m3"
        : _options.EmbeddingModel.Trim();

    public async Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        try
        {
            var baseUrl = _options.BaseUrl.TrimEnd('/');
            using var response = await httpClient.PostAsJsonAsync(
                $"{baseUrl}/api/embed",
                new { model = ModelName, input = text },
                cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                if (doc.RootElement.TryGetProperty("embeddings", out var embeddingsEl) &&
                    embeddingsEl.ValueKind == JsonValueKind.Array &&
                    embeddingsEl.GetArrayLength() > 0)
                {
                    return NormalizeL2(ReadFloatArray(embeddingsEl[0]));
                }
            }

            // Fallback cho phiên bản Ollama cũ dùng /api/embeddings
            using var legacyResponse = await httpClient.PostAsJsonAsync(
                $"{baseUrl}/api/embeddings",
                new { model = ModelName, prompt = text },
                cancellationToken);

            if (!legacyResponse.IsSuccessStatusCode)
            {
                logger.LogWarning("Ollama embedding failed ({Status}) for model {Model}", legacyResponse.StatusCode, ModelName);
                return null;
            }

            await using var legacyStream = await legacyResponse.Content.ReadAsStreamAsync(cancellationToken);
            using var legacyDoc = await JsonDocument.ParseAsync(legacyStream, cancellationToken: cancellationToken);
            if (legacyDoc.RootElement.TryGetProperty("embedding", out var embeddingEl) &&
                embeddingEl.ValueKind == JsonValueKind.Array)
            {
                return NormalizeL2(ReadFloatArray(embeddingEl));
            }

            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Ollama embedding unavailable for model {Model}; continuing with FTS5 fallback.", ModelName);
            return null;
        }
    }

    public async Task<IReadOnlyList<float[]?>> EmbedBatchAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken = default)
    {
        var results = new float[]?[texts.Count];
        for (var i = 0; i < texts.Count; i++)
        {
            results[i] = await EmbedAsync(texts[i], cancellationToken);
        }
        return results;
    }

    public static float[] NormalizeL2(float[] vector)
    {
        if (vector.Length == 0)
            return vector;

        double sumSq = 0;
        for (var i = 0; i < vector.Length; i++)
            sumSq += (double)vector[i] * vector[i];

        var norm = Math.Sqrt(sumSq);
        if (norm <= 1e-12)
            return vector;

        var normalized = new float[vector.Length];
        for (var i = 0; i < vector.Length; i++)
            normalized[i] = (float)(vector[i] / norm);

        return normalized;
    }

    private static float[] ReadFloatArray(JsonElement arrayElement)
    {
        var len = arrayElement.GetArrayLength();
        var result = new float[len];
        var idx = 0;
        foreach (var item in arrayElement.EnumerateArray())
        {
            result[idx++] = item.GetSingle();
        }
        return result;
    }
}
