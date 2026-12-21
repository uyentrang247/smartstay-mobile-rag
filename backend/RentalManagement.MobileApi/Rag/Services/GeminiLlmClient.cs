using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Gọi Gemini REST API (mặc định gemini-2.5-flash-lite) để sinh câu trả lời RAG nhanh (~1–2s).
/// Trả về Success = false gọn gàng khi thiếu API key, lỗi mạng, timeout hoặc JSON bất thường.
/// </summary>
public class GeminiLlmClient(
    HttpClient httpClient,
    IOptions<GeminiOptions> options,
    ILogger<GeminiLlmClient> logger) : ILlmGenerator
{
    private readonly GeminiOptions _options = options.Value;

    public string ProviderName => "Gemini";

    public async Task<LlmGenerateResult> GenerateAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            return new LlmGenerateResult(false, string.Empty, ProviderName, "Chưa cấu hình Gemini:ApiKey.");

        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "https://generativelanguage.googleapis.com"
            : _options.BaseUrl.TrimEnd('/');
        var model = string.IsNullOrWhiteSpace(_options.Model)
            ? "gemini-2.5-flash-lite"
            : _options.Model.Trim();
        var endpoint = $"{baseUrl}/v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(_options.ApiKey)}";

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = systemPrompt } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = userPrompt } }
                }
            },
            generationConfig = new
            {
                temperature = 0.2,
                maxOutputTokens = 600
            }
        };

        try
        {
            using var response = await httpClient.PostAsJsonAsync(endpoint, payload, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Gemini request failed with status {StatusCode}", response.StatusCode);
                return new LlmGenerateResult(false, string.Empty, ProviderName, $"Gemini HTTP {(int)response.StatusCode}");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (doc.RootElement.TryGetProperty("candidates", out var candidates) &&
                candidates.ValueKind == JsonValueKind.Array &&
                candidates.GetArrayLength() > 0)
            {
                var first = candidates[0];
                if (first.TryGetProperty("content", out var content) &&
                    content.TryGetProperty("parts", out var parts) &&
                    parts.ValueKind == JsonValueKind.Array &&
                    parts.GetArrayLength() > 0 &&
                    parts[0].TryGetProperty("text", out var textEl))
                {
                    var text = textEl.GetString()?.Trim() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(text))
                        return new LlmGenerateResult(true, text, $"Gemini:{model}");
                }
            }

            return new LlmGenerateResult(false, string.Empty, ProviderName, "Gemini trả về phản hồi rỗng.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Gemini LLM unavailable.");
            return new LlmGenerateResult(false, string.Empty, ProviderName, ex.Message);
        }
    }
}
