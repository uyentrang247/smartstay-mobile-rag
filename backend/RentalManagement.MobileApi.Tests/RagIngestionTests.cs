using System.Net;
using System.Security.Claims;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Controllers;
using RentalManagement.MobileApi.Rag.Data;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;

namespace RentalManagement.MobileApi.Tests;

public class RagIngestionTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"smartstay_ingest_test_{Guid.NewGuid():N}.db");
    private readonly RagVectorStore _store;
    private readonly DocumentExtractor _extractor = new();
    private readonly TextChunker _textChunker = new();

    public RagIngestionTests()
    {
        _store = new RagVectorStore($"Data Source={_dbPath};Pooling=False");
    }

    public void Dispose()
    {
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }

    [Fact]
    public async Task DocumentExtractor_ExtractsDocxHeadingsAndText_AndRejectsUnsupportedExtension()
    {
        using var docxStream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(docxStream, WordprocessingDocumentType.Document, true))
        {
            var mainPart = doc.AddMainDocumentPart();
            mainPart.Document = new Document(
                new Body(
                    CreateStyledParagraph("Nội quy chung", "Heading1"),
                    CreateStyledParagraph("Giờ đóng cổng là 23h00 hàng ngày.", null)));
            mainPart.Document.Save();
        }
        docxStream.Position = 0;

        var extracted = await _extractor.ExtractTextAsync(docxStream, "noi-quy.docx");
        Assert.Contains("# Nội quy chung", extracted);
        Assert.Contains("23h00", extracted);

        using var badStream = new MemoryStream(Encoding.UTF8.GetBytes("binary"));
        await Assert.ThrowsAsync<ArgumentException>(() => _extractor.ExtractTextAsync(badStream, "virus.exe"));
    }

    [Fact]
    public void TextChunker_SupportsFixedSizeRecursiveAndStructureAwareWithParentChild()
    {
        var sample = """
            # Nội quy Nhà trọ Ánh Dương
            ## Điều 1: Giờ giấc ra vào
            Cổng đóng lúc 23h00. Về muộn báo trước cho quản lý.

            ## Điều 2: Điện nước và vệ sinh
            Giá điện 3.500đ/kWh, nước 15.000đ/m3. Đổ rác trước 20h00.
            """;

        var structured = _textChunker.Chunk(sample, ChunkStrategies.StructureAware, maxTokens: 320, overlapRatio: 0.15);
        Assert.Equal(2, structured.Count);
        Assert.Contains("Điều 1", structured[0].HeadingPath);
        Assert.Contains("23h00", structured[0].Content);
        Assert.Contains("Điều 1", structured[0].ParentContent);
        Assert.Contains("Điều 2", structured[1].HeadingPath);

        var fixedChunks = _textChunker.Chunk(sample, ChunkStrategies.FixedSize, maxTokens: 64, overlapRatio: 0.15);
        Assert.NotEmpty(fixedChunks);

        var recursiveChunks = _textChunker.Chunk(sample, ChunkStrategies.Recursive, maxTokens: 64, overlapRatio: 0.15);
        Assert.NotEmpty(recursiveChunks);
    }

    [Fact]
    public async Task AgenticChunker_ParsesJsonChunks_AndFallsBackToStructureAwareWhenOffline()
    {
        var okHandler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"response":"{\"chunks\":[{\"heading\":\"Giờ đóng cổng\",\"content\":\"Đóng cổng lúc 23h00.\"}]}"}""",
                Encoding.UTF8,
                "application/json")
        });

        var agenticOk = new AgenticChunker(
            new HttpClient(okHandler),
            Options.Create(new OllamaOptions { BaseUrl = "http://localhost:11434", Model = "qwen3:1.7b" }),
            _textChunker,
            NullLogger<AgenticChunker>.Instance);

        var (okChunks, okFallback) = await agenticOk.ChunkAsync("Đóng cổng lúc 23h00.");
        Assert.False(okFallback);
        Assert.Single(okChunks);
        Assert.Equal("Giờ đóng cổng", okChunks[0].HeadingPath);

        var offlineHandler = new StubHttpMessageHandler(_ => throw new HttpRequestException("Ollama offline"));
        var agenticOffline = new AgenticChunker(
            new HttpClient(offlineHandler),
            Options.Create(new OllamaOptions { BaseUrl = "http://localhost:11434", Model = "qwen3:1.7b" }),
            _textChunker,
            NullLogger<AgenticChunker>.Instance);

        var (fbChunks, usedFallback) = await agenticOffline.ChunkAsync("# Điều 1\nĐóng cổng lúc 23h00.");
        Assert.True(usedFallback);
        Assert.Single(fbChunks);
        Assert.Equal("Điều 1", fbChunks[0].HeadingPath);
    }

    [Fact]
    public async Task DocumentsController_EnforcesLandlordIsolation_AndIndexesVersions()
    {
        var embedder = new StubEmbeddingClient();
        var offlineAgentic = new AgenticChunker(
            new HttpClient(new StubHttpMessageHandler(_ => throw new HttpRequestException("offline"))),
            Options.Create(new OllamaOptions()),
            _textChunker,
            NullLogger<AgenticChunker>.Instance);

        var ingestion = new DocumentIngestionService(
            _store,
            _extractor,
            _textChunker,
            offlineAgentic,
            embedder,
            Options.Create(new RagOptions()));

        var landlord1Controller = CreateController(ingestion, embedder, landlordId: 1);
        var landlord2Controller = CreateController(ingestion, embedder, landlordId: 2);

        var createdResult = await landlord1Controller.IngestText(new IngestTextRequest
        {
            Title = "Nội quy nhà trọ",
            Category = "NOI_QUY",
            Content = "# Điều 1\nKhông nuôi thú cưng trong phòng."
        }, CancellationToken.None);

        var objResult = Assert.IsType<ObjectResult>(createdResult.Result);
        Assert.Equal(StatusCodes.Status201Created, objResult.StatusCode);
        var payload = Assert.IsType<ApiResponse<IngestDocumentResponse>>(objResult.Value);
        Assert.Equal(1, payload.Data!.Version);
        Assert.Equal(1, payload.Data.EmbeddedChunkCount);

        // Chủ trọ 2 không xem và không xóa được tài liệu của Chủ trọ 1
        Assert.IsType<NotFoundObjectResult>(landlord2Controller.GetById(payload.Data.Id).Result);
        Assert.IsType<NotFoundObjectResult>((await landlord2Controller.Delete(payload.Data.Id)).Result);

        // Chủ trọ 1 nạp lại cùng tiêu đề -> tự tăng lên version 2
        var v2Result = await landlord1Controller.IngestText(new IngestTextRequest
        {
            Title = "Nội quy nhà trọ",
            Category = "NOI_QUY",
            Content = "# Điều 1\nCho phép nuôi mèo nếu giữ vệ sinh.",
            ChunkStrategy = ChunkStrategies.Agentic
        }, CancellationToken.None);

        var v2Obj = Assert.IsType<ObjectResult>(v2Result.Result);
        var v2Payload = Assert.IsType<ApiResponse<IngestDocumentResponse>>(v2Obj.Value);
        Assert.Equal(2, v2Payload.Data!.Version);
        Assert.True(v2Payload.Data.AgenticFallbackUsed);
    }

    private DocumentsController CreateController(
        DocumentIngestionService ingestion,
        IEmbeddingClient embedder,
        long landlordId)
    {
        var controller = new DocumentsController(_store, ingestion, embedder);
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, landlordId.ToString()),
                new Claim(ClaimTypes.Role, UserRoles.Landlord),
                new Claim("landlord_id", landlordId.ToString())
            ],
            "TestAuth");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        return controller;
    }

    private static Paragraph CreateStyledParagraph(string text, string? styleId)
    {
        var p = new Paragraph();
        if (!string.IsNullOrWhiteSpace(styleId))
            p.ParagraphProperties = new ParagraphProperties(new ParagraphStyleId { Val = styleId });
        p.AppendChild(new Run(new Text(text)));
        return p;
    }

    private sealed class StubEmbeddingClient : IEmbeddingClient
    {
        public string ModelName => "bge-m3";
        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) =>
            Task.FromResult<float[]?>([0.6f, 0.8f]);
        public Task<IReadOnlyList<float[]?>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<float[]?>>(texts.Select(_ => (float[]?)[0.6f, 0.8f]).ToList());
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
