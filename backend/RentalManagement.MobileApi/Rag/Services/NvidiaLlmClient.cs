using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Gọi NVIDIA NIM Chat Completions (OpenAI-compatible HTTPS API, mặc định nemotron-3.5-lightning-30b-a3b).
/// Đọc khóa từ Nvidia:ApiKey (user-secrets) hoặc biến môi trường NVIDIA_API_KEY; tuyệt đối không ghi log secret/body.
/// </summary>
public class NvidiaLlmClient(
    HttpClient httpClient,
    IOptions<NvidiaOptions> options,
    ILogger<NvidiaLlmClient> logger) : ILlmGenerator
{
    public const string DefaultModel = "nvidia/nemotron-3.5-lightning-30b-a3b";
    public const string DefaultBaseUrl = "https://integrate.api.nvidia.com/v1/";

    private readonly NvidiaOptions _options = options.Value;

    public string ProviderName => "NVIDIA";

    internal static string ResolveApiKey(NvidiaOptions options) =>
        (!string.IsNullOrWhiteSpace(options.ApiKey)
            ? options.ApiKey
            : Environment.GetEnvironmentVariable("NVIDIA_API_KEY") ?? string.Empty).Trim();

    public async Task<LlmGenerateResult> GenerateAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default)
    {
        var apiKey = ResolveApiKey(_options);
        if (string.IsNullOrWhiteSpace(apiKey))
            return new LlmGenerateResult(false, string.Empty, ProviderName, "Chưa cấu hình Nvidia:ApiKey.");

        var baseUrlRaw = string.IsNullOrWhiteSpace(_options.BaseUrl) ? DefaultBaseUrl : _options.BaseUrl.Trim();
        if (!baseUrlRaw.EndsWith('/'))
            baseUrlRaw += "/";

        if (!Uri.TryCreate(baseUrlRaw, UriKind.Absolute, out var baseUri) || baseUri.Scheme != Uri.UriSchemeHttps)
            return new LlmGenerateResult(false, string.Empty, ProviderName, "NVIDIA yêu cầu BaseUrl HTTPS hợp lệ.");

        var model = string.IsNullOrWhiteSpace(_options.Model) ? DefaultModel : _options.Model.Trim();
        var endpoint = new Uri(baseUri, "chat/completions");

        var payload = new
        {
            model,
            stream = false,
            temperature = 0.2,
            max_tokens = Math.Clamp(_options.MaxOutputTokens, 256, 4096),
            reasoning_budget = Math.Clamp(_options.ReasoningBudget, 128, 1024),
            chat_template_kwargs = new { enable_thinking = _options.EnableThinking },
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = JsonContent.Create(payload)
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("NVIDIA request failed with status {StatusCode}", response.StatusCode);
                return new LlmGenerateResult(false, string.Empty, ProviderName, $"NVIDIA HTTP {(int)response.StatusCode}");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array &&
                choices.GetArrayLength() > 0)
            {
                var first = choices[0];
                if (first.TryGetProperty("message", out var message) &&
                    message.TryGetProperty("content", out var contentEl) &&
                    contentEl.ValueKind == JsonValueKind.String)
                {
                    var cleaned = OllamaLlmClient.StripThinkTags(contentEl.GetString() ?? string.Empty);
                    if (!string.IsNullOrWhiteSpace(cleaned))
                        return new LlmGenerateResult(true, cleaned, $"NVIDIA:{model}");
                }
            }

            return new LlmGenerateResult(false, string.Empty, ProviderName, "NVIDIA trả về phản hồi rỗng.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "NVIDIA LLM unavailable.");
            return new LlmGenerateResult(false, string.Empty, ProviderName, ex.Message);
        }
    }
}
