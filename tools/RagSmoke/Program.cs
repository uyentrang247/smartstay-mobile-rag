using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Data;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;

var dbPath = Path.Combine(Path.GetTempPath(), $"smartstay_ollama_{Guid.NewGuid():N}.db");
try
{
    var options = Options.Create(new OllamaOptions { BaseUrl = "http://127.0.0.1:11434", EmbeddingModel = "bge-m3", Model = "qwen3:1.7b" });
    using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
    var embedding = new OllamaEmbeddingClient(http, options, NullLogger<OllamaEmbeddingClient>.Instance);
    var store = new RagVectorStore($"Data Source={dbPath};Pooling=False");
    var docs = new[] { "an", "binh", "chi" };
    for (var i = 0; i < docs.Length; i++)
    {
        var filename = $"noi-quy-khu-tro-{docs[i]}.md";
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "backend", "RentalManagement.MobileApi", "Rag", "Knowledge", filename));
        var content = await File.ReadAllTextAsync(path);
        var vector = await embedding.EmbedAsync(content) ?? throw new InvalidOperationException($"Embedding failed for {filename}. Check Ollama logs and available RAM/VRAM.");
        store.SaveDocumentWithChunks(i + 1, filename, "NOI_QUY", filename, ChunkStrategies.StructureAware, content,
            [(new ChunkDraft { Content = content }, vector, embedding.ModelName)]);
    }

    var retriever = new HybridRetriever(store, embedding);
    var reranker = new RerankerService(http, options, NullLogger<RerankerService>.Instance);
    for (var landlordId = 1; landlordId <= 3; landlordId++)
    {
        var candidates = await retriever.RetrieveAsync(landlordId, "Giờ đóng cổng là mấy giờ?");
        if (candidates.Count != 1 || candidates[0].Chunk.LandlordId != landlordId)
            throw new InvalidOperationException($"Retrieval isolation failed for landlord {landlordId}.");
        var ranked = await reranker.RerankAsync("Giờ đóng cổng là mấy giờ?", candidates, threshold: 0);
        if (ranked.Count != 1 || ranked[0].Chunk.LandlordId != landlordId)
            throw new InvalidOperationException($"Rerank isolation failed for landlord {landlordId}.");
        Console.WriteLine($"Landlord {landlordId}: retrieved and reranked document {ranked[0].Chunk.DocumentTitle}");
    }
}
finally { if (File.Exists(dbPath)) File.Delete(dbPath); }
