using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Gọi Ollama LLM cục bộ (mặc định qwen3:1.7b) để chạy offline hoặc fallback khi Gemini lỗi.
/// Tự động loại bỏ khối suy luận &lt;think&gt;...&lt;/think&gt; của các model họ qwen3.
/// </summary>
public class OllamaLlmClient(
    HttpClient httpClient,
    IOptions<OllamaOptions> options,
    ILogger<OllamaLlmClient> logger) : ILlmGenerator
{
    private static readonly Regex ThinkBlockRegex = new(
        @"<think>[\s\S]*?</think>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly OllamaOptions _options = options.Value;

    public string ProviderName => "Ollama";

    public async Task<LlmGenerateResult> GenerateAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "http://127.0.0.1:11434"
            : _options.BaseUrl.TrimEnd('/');
        var model = string.IsNullOrWhiteSpace(_options.Model)
            ? "qwen3:1.7b"
            : _options.Model.Trim();

        var payload = new
        {
            model,
            system = systemPrompt,
            prompt = userPrompt,
            stream = false,
            options = new
            {
                temperature = 0.2
            }
        };

        try
        {
            using var response = await httpClient.PostAsJsonAsync($"{baseUrl}/api/generate", payload, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Ollama generate failed with status {StatusCode} for model {Model}", response.StatusCode, model);
                return new LlmGenerateResult(false, string.Empty, ProviderName, $"Ollama HTTP {(int)response.StatusCode}");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (!doc.RootElement.TryGetProperty("response", out var responseEl))
                return new LlmGenerateResult(false, string.Empty, ProviderName, "Ollama trả về JSON thiếu trường response.");

            var raw = responseEl.GetString() ?? string.Empty;
            var cleaned = StripThinkTags(raw);
            if (string.IsNullOrWhiteSpace(cleaned))
                return new LlmGenerateResult(false, string.Empty, ProviderName, "Ollama trả về nội dung rỗng.");

            return new LlmGenerateResult(true, cleaned, $"Ollama:{model}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Ollama LLM unavailable for model {Model}.", model);
            return new LlmGenerateResult(false, string.Empty, ProviderName, ex.Message);
        }
    }

    public static string StripThinkTags(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        return ThinkBlockRegex.Replace(text, string.Empty).Trim();
    }
}
