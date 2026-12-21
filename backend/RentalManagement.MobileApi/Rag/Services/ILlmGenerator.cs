using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

public interface ILlmGenerator
{
    string ProviderName { get; }
    Task<LlmGenerateResult> GenerateAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default);
}
