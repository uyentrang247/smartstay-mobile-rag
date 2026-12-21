using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Dual LLM router theo cấu hình Llm:Provider:
/// - Gemini: chỉ gọi Gemini.
/// - Ollama: chỉ gọi Ollama.
/// - Auto (mặc định): ưu tiên Gemini, nếu thất bại hoặc thiếu API key thì tự fallback sang Ollama.
/// </summary>
public class CompositeLlmClient(
    GeminiLlmClient geminiClient,
    OllamaLlmClient ollamaClient,
    IOptions<LlmOptions> options,
    ILogger<CompositeLlmClient> logger) : ILlmGenerator
{
    public string ProviderName => string.IsNullOrWhiteSpace(options.Value.Provider)
        ? "Auto"
        : options.Value.Provider.Trim();

    public async Task<LlmGenerateResult> GenerateAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default)
    {
        var mode = ProviderName.ToLowerInvariant();
        if (mode == "gemini")
            return await geminiClient.GenerateAsync(systemPrompt, userPrompt, cancellationToken);

        if (mode == "ollama")
            return await ollamaClient.GenerateAsync(systemPrompt, userPrompt, cancellationToken);

        var geminiResult = await geminiClient.GenerateAsync(systemPrompt, userPrompt, cancellationToken);
        if (geminiResult.Success)
            return geminiResult;

        logger.LogWarning("Gemini unavailable ({Reason}); falling back to Ollama.", geminiResult.Error);
        return await ollamaClient.GenerateAsync(systemPrompt, userPrompt, cancellationToken);
    }
}
