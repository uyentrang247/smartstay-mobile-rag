using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Multi-Provider LLM router theo cấu hình Llm:Provider:
/// - Nvidia: chỉ gọi NVIDIA NIM.
/// - Gemini: chỉ gọi Gemini.
/// - Ollama: chỉ gọi Ollama local.
/// - Auto (mặc định): ưu tiên NVIDIA NIM -> fallback Gemini -> fallback Ollama local.
/// </summary>
public class CompositeLlmClient(
    NvidiaLlmClient nvidiaClient,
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
        if (mode == "nvidia")
            return await nvidiaClient.GenerateAsync(systemPrompt, userPrompt, cancellationToken);

        if (mode == "gemini")
            return await geminiClient.GenerateAsync(systemPrompt, userPrompt, cancellationToken);

        if (mode == "ollama")
            return await ollamaClient.GenerateAsync(systemPrompt, userPrompt, cancellationToken);

        var nvidiaResult = await nvidiaClient.GenerateAsync(systemPrompt, userPrompt, cancellationToken);
        if (nvidiaResult.Success)
            return nvidiaResult;

        logger.LogWarning("NVIDIA unavailable ({Reason}); falling back to Gemini.", nvidiaResult.Error);
        var geminiResult = await geminiClient.GenerateAsync(systemPrompt, userPrompt, cancellationToken);
        if (geminiResult.Success)
            return geminiResult;

        logger.LogWarning("Gemini unavailable ({Reason}); falling back to Ollama.", geminiResult.Error);
        return await ollamaClient.GenerateAsync(systemPrompt, userPrompt, cancellationToken);
    }
}
