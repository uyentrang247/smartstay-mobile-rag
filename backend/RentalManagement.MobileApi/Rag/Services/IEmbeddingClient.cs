namespace RentalManagement.MobileApi.Rag.Services;

public interface IEmbeddingClient
{
    string ModelName { get; }
    Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<float[]?>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default);
}
