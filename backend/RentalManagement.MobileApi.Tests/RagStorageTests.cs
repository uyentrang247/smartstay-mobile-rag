using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Data;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;

namespace RentalManagement.MobileApi.Tests;

public class RagStorageTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"smartstay_rag_test_{Guid.NewGuid():N}.db");
    private readonly RagVectorStore _store;

    public RagStorageTests()
    {
        _store = new RagVectorStore($"Data Source={_dbPath};Pooling=False");
    }

    public void Dispose()
    {
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }

    [Fact]
    public void SaveDocument_SameTitle_IncrementsVersion_ArchivesOld_AndPurgesOldFts()
    {
        var v1 = _store.SaveDocumentWithChunks(
            landlordId: 1,
            title: "Nội quy nhà trọ Ánh Dương",
            category: "NOI_QUY",
            sourceFileName: "noi-quy-v1.md",
            chunkStrategy: ChunkStrategies.StructureAware,
            rawContent: "Giờ đóng cổng là 22h30.",
            chunks:
            [
                (new ChunkDraft { ChunkIndex = 0, HeadingPath = "Điều 1", Content = "Giờ đóng cổng là 22h30." }, new[] { 0.6f, 0.8f }, "bge-m3")
            ]);

        var v2 = _store.SaveDocumentWithChunks(
            landlordId: 1,
            title: "  Nội quy nhà trọ Ánh Dương  ",
            category: "NOI_QUY",
            sourceFileName: "noi-quy-v2.md",
            chunkStrategy: ChunkStrategies.StructureAware,
            rawContent: "Giờ đóng cổng mới là 23h30.",
            chunks:
            [
                (new ChunkDraft { ChunkIndex = 0, HeadingPath = "Điều 1", Content = "Giờ đóng cổng mới là 23h30." }, new[] { 0.8f, 0.6f }, "bge-m3")
            ]);

        Assert.Equal(1, v1.Version);
        Assert.Equal(2, v2.Version);

        var activeDocs = _store.GetDocuments(landlordId: 1, includeArchived: false);
        Assert.Single(activeDocs);
        Assert.Equal(2, activeDocs[0].Version);

        var allDocs = _store.GetDocuments(landlordId: 1, includeArchived: true);
        Assert.Equal(2, allDocs.Count);
        Assert.Contains(allDocs, d => d.Version == 1 && d.Status == RagDocumentStatuses.Archived);
        Assert.Contains(allDocs, d => d.Version == 2 && d.Status == RagDocumentStatuses.Active);

        // Bản cũ (22h30) đã bị xóa khỏi FTS5, bản mới (23h30) tìm thấy bình thường
        Assert.Empty(_store.SearchFts(landlordId: 1, "22h30"));
        var hits = _store.SearchFts(landlordId: 1, "23h30");
        Assert.Single(hits);
        Assert.Equal(2, hits[0].Chunk.DocumentVersion);
    }

    [Fact]
    public void MultiTenantIsolation_LandlordACannotReadSearchOrDeleteLandlordB()
    {
        var docA = _store.SaveDocumentWithChunks(
            landlordId: 1,
            title: "Nội quy Ánh Dương",
            category: "NOI_QUY",
            sourceFileName: "a.md",
            chunkStrategy: ChunkStrategies.StructureAware,
            rawContent: "Giá điện 3500đ/kWh tại Ánh Dương.",
            chunks:
            [
                (new ChunkDraft { ChunkIndex = 0, HeadingPath = "Giá điện", Content = "Giá điện 3500đ/kWh tại Ánh Dương." }, new[] { 1f, 0f }, "bge-m3")
            ]);

        var docB = _store.SaveDocumentWithChunks(
            landlordId: 2,
            title: "Nội quy Bình Minh",
            category: "NOI_QUY",
            sourceFileName: "b.md",
            chunkStrategy: ChunkStrategies.StructureAware,
            rawContent: "Giá điện 4000đ/kWh tại Bình Minh.",
            chunks:
            [
                (new ChunkDraft { ChunkIndex = 0, HeadingPath = "Giá điện", Content = "Giá điện 4000đ/kWh tại Bình Minh." }, new[] { 0f, 1f }, "bge-m3")
            ]);

        // Landlord 1 không thể xem/tìm/xóa tài liệu của Landlord 2
        Assert.Null(_store.GetDocumentById(landlordId: 1, docB.Id));
        Assert.False(_store.DeleteDocument(landlordId: 1, docB.Id));
        Assert.Empty(_store.SearchFts(landlordId: 1, "Bình Minh"));

        // Landlord 2 vẫn còn nguyên tài liệu của mình
        Assert.NotNull(_store.GetDocumentById(landlordId: 2, docB.Id));
        Assert.Single(_store.SearchFts(landlordId: 2, "Bình Minh"));
        Assert.Single(_store.GetActiveEmbeddedChunks(landlordId: 1, "bge-m3"));
        Assert.Equal(docA.Id, _store.GetActiveEmbeddedChunks(landlordId: 1, "bge-m3")[0].DocumentId);
    }

    [Fact]
    public void DeleteDocument_PurgesChunksAndFtsCompletely()
    {
        var doc = _store.SaveDocumentWithChunks(
            landlordId: 3,
            title: "Quy định gửi xe",
            category: "NOI_QUY",
            sourceFileName: "xe.txt",
            chunkStrategy: ChunkStrategies.StructureAware,
            rawContent: "Phí gửi xe máy 100k/tháng.",
            chunks:
            [
                (new ChunkDraft { ChunkIndex = 0, HeadingPath = "Gửi xe", Content = "Phí gửi xe máy 100k/tháng." }, new[] { 1f, 0f }, "bge-m3")
            ]);

        Assert.True(_store.DeleteDocument(landlordId: 3, doc.Id));
        Assert.Null(_store.GetDocumentById(landlordId: 3, doc.Id));
        Assert.Empty(_store.GetChunksByDocument(landlordId: 3, doc.Id));
        Assert.Empty(_store.SearchFts(landlordId: 3, "gửi xe"));
        Assert.Empty(_store.GetActiveEmbeddedChunks(landlordId: 3, "bge-m3"));
    }

    [Fact]
    public void EmbeddingDriftGuard_FiltersOnlyMatchingEmbeddingModel()
    {
        _store.SaveDocumentWithChunks(
            landlordId: 5,
            title: "Tài liệu model cũ",
            category: "NOI_QUY",
            sourceFileName: "old.md",
            chunkStrategy: ChunkStrategies.StructureAware,
            rawContent: "Nội dung cũ",
            chunks:
            [
                (new ChunkDraft { ChunkIndex = 0, HeadingPath = "Mục 1", Content = "Nội dung cũ" }, new[] { 1f, 0f }, "nomic-embed-text")
            ]);

        _store.SaveDocumentWithChunks(
            landlordId: 5,
            title: "Tài liệu bge-m3",
            category: "NOI_QUY",
            sourceFileName: "new.md",
            chunkStrategy: ChunkStrategies.StructureAware,
            rawContent: "Nội dung mới",
            chunks:
            [
                (new ChunkDraft { ChunkIndex = 0, HeadingPath = "Mục 1", Content = "Nội dung mới" }, new[] { 0.6f, 0.8f }, "bge-m3")
            ]);

        var chunks = _store.GetActiveEmbeddedChunks(landlordId: 5, "bge-m3");
        Assert.Single(chunks);
        Assert.Equal("bge-m3", chunks[0].EmbeddingModel);
        Assert.NotNull(chunks[0].Embedding);
        Assert.Equal(2, chunks[0].Embedding!.Length);

        var stats = _store.GetStats(landlordId: 5, "bge-m3");
        Assert.Equal(2, stats.ActiveDocuments);
        Assert.Equal(2, stats.ActiveChunks);
        Assert.Equal(1, stats.EmbeddedChunks);
    }

    [Fact]
    public async Task OllamaEmbeddingClient_NormalizesL2_AndReturnsNullWhenOffline()
    {
        var okHandler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"embeddings":[[3.0,4.0]]}""", Encoding.UTF8, "application/json")
        });

        var client = new OllamaEmbeddingClient(
            new HttpClient(okHandler),
            Options.Create(new OllamaOptions { BaseUrl = "http://localhost:11434", EmbeddingModel = "bge-m3" }),
            NullLogger<OllamaEmbeddingClient>.Instance);

        var vec = await client.EmbedAsync("Giờ đóng cổng");
        Assert.NotNull(vec);
        Assert.Equal(2, vec!.Length);
        Assert.InRange(vec[0], 0.599f, 0.601f);
        Assert.InRange(vec[1], 0.799f, 0.801f);

        var offlineHandler = new StubHttpMessageHandler(_ => throw new HttpRequestException("Connection refused"));
        var offlineClient = new OllamaEmbeddingClient(
            new HttpClient(offlineHandler),
            Options.Create(new OllamaOptions { BaseUrl = "http://localhost:11434", EmbeddingModel = "bge-m3" }),
            NullLogger<OllamaEmbeddingClient>.Instance);

        var nullVec = await offlineClient.EmbedAsync("Giờ đóng cổng");
        Assert.Null(nullVec);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
