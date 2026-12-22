using RentalManagement.MobileApi.Rag.Data;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;

namespace RentalManagement.MobileApi.Tests;

public class HybridRetrieverTests
{
    private sealed class UnavailableEmbedding : IEmbeddingClient
    {
        public string ModelName => "bge-m3";
        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>(null);
        public Task<IReadOnlyList<float[]?>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<float[]?>>(texts.Select(_ => (float[]?)null).ToList());
    }
    private sealed class FakeEmbedding : IEmbeddingClient
    {
        public string ModelName => "bge-m3";
        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>([1, 0]);
        public Task<IReadOnlyList<float[]?>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<float[]?>>(texts.Select(_ => (float[]?)[1, 0]).ToList());
    }

    [Fact]
    public async Task Retrieve_CombinesFtsAndDense_WithoutCrossLandlordData()
    {
        var path = Path.Combine(Path.GetTempPath(), $"smartstay_retrieval_{Guid.NewGuid():N}.db");
        try
        {
            var store = new RagVectorStore($"Data Source={path};Pooling=False");
            var own = store.SaveDocumentWithChunks(1, "Nội quy A", "NOI_QUY", "a.md", "StructureAware", "Giờ cổng", [
                (new ChunkDraft { Content = "Giờ cổng là 22 giờ" }, new float[] { 1, 0 }, "bge-m3")]);
            store.SaveDocumentWithChunks(2, "Nội quy B", "NOI_QUY", "b.md", "StructureAware", "Giờ cổng", [
                (new ChunkDraft { Content = "Giờ cổng là 23 giờ" }, new float[] { 1, 0 }, "bge-m3")]);
            var retriever = new HybridRetriever(store, new FakeEmbedding());
            var result = await retriever.RetrieveAsync(1, "Giờ cổng");
            Assert.Single(result);
            Assert.Equal(own.Id, result[0].Chunk.DocumentId);
            Assert.Equal(1, result[0].Chunk.LandlordId);
            Assert.True(result[0].Score > 1.0 / 61);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task Retrieve_UsesFtsOnly_WhenOllamaEmbeddingUnavailable()
    {
        var path = Path.Combine(Path.GetTempPath(), $"smartstay_fts_{Guid.NewGuid():N}.db");
        try
        {
            var store = new RagVectorStore($"Data Source={path};Pooling=False");
            store.SaveDocumentWithChunks(1, "Nội quy A", "NOI_QUY", "a.md", "StructureAware", "Cổng đóng 22 giờ", [
                (new ChunkDraft { Content = "Cổng đóng 22 giờ" }, null, "bge-m3")]);
            store.SaveDocumentWithChunks(2, "Nội quy B", "NOI_QUY", "b.md", "StructureAware", "Cổng đóng 23 giờ", [
                (new ChunkDraft { Content = "Cổng đóng 23 giờ" }, null, "bge-m3")]);
            var results = await new HybridRetriever(store, new UnavailableEmbedding()).RetrieveAsync(1, "Cổng đóng");
            Assert.Single(results);
            Assert.Equal(1, results[0].Chunk.LandlordId);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
