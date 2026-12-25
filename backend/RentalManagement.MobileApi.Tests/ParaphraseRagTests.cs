using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Rag.Data;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;

namespace RentalManagement.MobileApi.Tests;

public class ParaphraseRagTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"smartstay_paraphrase_{Guid.NewGuid():N}.db");
    private readonly RagVectorStore _vectorStore;
    private readonly QueryRouter _router = new();

    public ParaphraseRagTests()
    {
        _vectorStore = new RagVectorStore($"Data Source={_dbPath};Pooling=False");
    }

    public void Dispose()
    {
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }

    [Theory]
    [InlineData("Tối mấy giờ khóa cửa không cho về nữa?", "Điều 1", "23h00")]
    [InlineData("Cho bạn ngủ nhờ một đêm có bị tính thêm tiền không?", "Điều 5", "50.000")]
    [InlineData("Nuôi cún con trong phòng được không?", "Điều 5", "thú cưng")]
    [InlineData("Vứt rác lúc mấy giờ mỗi ngày?", "Điều 4", "20h00")]
    [InlineData("Tiền giữ xe máy tháng bao nhiêu?", "Điều 3", "100.000")]
    [InlineData("Rớt thẻ từ thì làm lại mất bao nhiêu?", "Điều 6", "50.000")]
    public async Task ParaphrasedQuestions_RetrieveCorrectPolicyChunk_AndPassEvidenceCoverage(
        string paraphrasedQuestion,
        string expectedHeading,
        string expectedKeyword)
    {
        const long landlordId = 1;
        var chunker = new TextChunker();
        var fakeEmbed = new NullEmbeddingClient();
        var ollamaOpts = Options.Create(new OllamaOptions());
        var ragOpts = Options.Create(new RagOptions());
        var agentic = new AgenticChunker(new HttpClient(), ollamaOpts, chunker, NullLogger<AgenticChunker>.Instance);
        var ingestion = new DocumentIngestionService(_vectorStore, new DocumentExtractor(), chunker, agentic, fakeEmbed, ragOpts);

        const string policyText = """
            # Điều 1: Giờ đóng cổng
            Giờ đóng cổng chính là 23h00 và mở cổng lúc 05h00 sáng hôm sau.

            # Điều 2: Giá điện nước và Wifi
            Giá điện 3.500 đ/kWh, nước 15.000 đ/m³, phí wifi internet 50.000 đ/phòng/tháng.

            # Điều 3: Quy định gửi xe
            Phí gửi xe máy 100.000 đ/xe/tháng, tối đa 2 xe mỗi phòng.

            # Điều 4: Đổ rác và vệ sinh
            Khách bỏ rác vào thùng rác chung trước 20h00 hàng ngày.

            # Điều 5: Khách qua đêm và thú cưng
            Khách ở lại qua đêm phải đăng ký tạm trú và đóng phụ thu 50.000 đ/người/đêm. Không cho phép nuôi thú cưng chó mèo.

            # Điều 6: Mất thẻ từ và thanh toán
            Làm lại thẻ từ bị mất phí 50.000 đ/thẻ. Thanh toán tiền phòng trước ngày 05 hàng tháng.
            """;

        await ingestion.IngestTextAsync(landlordId, "Nội quy Khu trọ An", "NOI_QUY", policyText, "noi-quy-an.md");

        var route = _router.Route(paraphrasedQuestion);
        var retriever = new HybridRetriever(_vectorStore, fakeEmbed);
        var results = await retriever.RetrieveAsync(landlordId, route.SearchQuery, limit: 4);

        Assert.NotEmpty(results);
        var topMatch = results.FirstOrDefault(r =>
            r.Chunk.HeadingPath.Contains(expectedHeading, StringComparison.OrdinalIgnoreCase) &&
            r.Chunk.Content.Contains(expectedKeyword, StringComparison.OrdinalIgnoreCase));

        Assert.NotNull(topMatch);
        Assert.True(EvidenceCoverage.Covers(route.NormalizedQuery, [topMatch!]));
    }

    [Fact]
    public void EvidenceCoverage_StillBlocksOutOfScopeQuestions()
    {
        var chunk = new RetrievedChunk(
            new KnowledgeChunkRecord
            {
                Id = 1,
                HeadingPath = "Điều 3: Quy định gửi xe",
                Content = "Phí gửi xe máy 100.000 đ/xe/tháng."
            },
            0.9);

        Assert.False(EvidenceCoverage.Covers("Khu trọ có bãi đỗ xe ô tô không?", [chunk]));
        Assert.False(EvidenceCoverage.Covers("Khu trọ có hồ bơi không?", [chunk]));
        Assert.False(EvidenceCoverage.Covers("Ở lâu năm có được giảm giá không?", [chunk]));
    }

    [Fact]
    public void QueryRouter_HandlesNaturalAcknowledgments_SmallTalk_AndSkepticalPhrasing()
    {
        // 1. Xác nhận / cảm ơn đời thường
        var ack = _router.Route("ok tôi hiểu rồi cảm ơn nha");
        Assert.Equal(QueryIntent.Greeting, ack.Intent);
        Assert.Contains("hỗ trợ", ack.DirectReply);

        // 2. Hỏi danh tính bot vs người thật
        var identity = _router.Route("bạn là người thật hay AI vậy?");
        Assert.Equal(QueryIntent.SmallTalk, identity.Intent);
        Assert.Contains("trợ lý AI", identity.DirectReply);

        // 3. Tán gẫu ngoài phạm vi
        var offTopic = _router.Route("kể chuyện cười đi bạn ơi");
        Assert.Equal(QueryIntent.SmallTalk, offTopic.Intent);
        Assert.Contains("ngoài phạm vi", offTopic.DirectReply);

        // 4. Phản biện cụt ngủn không có chủ đề -> giải thích vai trò AI bám dữ liệu
        var skepticalGeneric = _router.Route("ủa tôi tưởng là vậy chứ");
        Assert.Equal(QueryIntent.SmallTalk, skepticalGeneric.Intent);
        Assert.Contains("dữ liệu", skepticalGeneric.DirectReply);

        // 5. Phản biện CÓ chứa chủ đề nhà trọ -> vẫn đi vào PolicyQa để RAG đính chính theo nội quy thật!
        var skepticalPolicy = _router.Route("ủa không phải 22h đóng cổng mới đúng à?");
        Assert.Equal(QueryIntent.PolicyQa, skepticalPolicy.Intent);
    }

    [Fact]
    public async Task AskAsync_RewritesImplicitConversationalQuestionViaLlm_AndRetrievesCorrectPolicy()
    {
        var dbOpts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_dbPath};Pooling=False")
            .Options;
        await using var db = new AppDbContext(dbOpts);
        await AppDbSeeder.SeedDevelopmentAsync(db);

        var landlord = await db.Users.FirstAsync(u => u.Role == "LANDLORD");
        var tenant = await db.Users.FirstAsync(u => u.Role == "TENANT" && u.LandlordId == landlord.Id);

        var chunker = new TextChunker();
        var fakeEmbed = new NullEmbeddingClient();
        var ollamaOpts = Options.Create(new OllamaOptions());
        var ragOpts = Options.Create(new RagOptions());
        var agentic = new AgenticChunker(new HttpClient(), ollamaOpts, chunker, NullLogger<AgenticChunker>.Instance);
        var ingestion = new DocumentIngestionService(_vectorStore, new DocumentExtractor(), chunker, agentic, fakeEmbed, ragOpts);

        await ingestion.IngestTextAsync(
            landlord.Id,
            "Nội quy Khu trọ An",
            "NOI_QUY",
            "# Điều 1: Giờ đóng cổng\nGiờ đóng cổng chính là 23h00 và mở cổng lúc 05h00 sáng hôm sau.",
            "noi-quy-an.md");

        var llmCalls = 0;
        var smartLlm = new TwoStepRewriteLlmGenerator((sys, _) =>
        {
            llmCalls++;
            return sys.Contains("Query Rewriter", StringComparison.Ordinal)
                ? "giờ đóng cổng mở cổng ban đêm"
                : "Khu trọ đóng cổng lúc 23h00 và mở lại lúc 05h00 sáng hôm sau.";
        });

        var askService = new RagAskService(
            db,
            _vectorStore,
            _router,
            new HybridRetriever(_vectorStore, fakeEmbed),
            new RerankerService(new HttpClient(), ollamaOpts, NullLogger<RerankerService>.Instance),
            smartLlm,
            new AnswerVerifier());

        // Câu ẩn ý hoàn toàn không chứa chữ "đóng cổng" hay "khóa cửa"
        var response = await askService.AskAsync(tenant.Id, new AskQuestionRequest
        {
            Question = "Tối đi sinh nhật bạn tới 1 giờ sáng mới chạy về thì sao?"
        });

        Assert.True(response.IsGrounded);
        Assert.Contains("23h00", response.Answer);
        Assert.NotEmpty(response.Citations);
        Assert.Equal(2, llmCalls); // Lần 1: Query Rewriter, Lần 2: Sinh câu trả lời

        // Câu ngoài phạm vi rõ ràng (hồ bơi) phải bị chặn ngay mà không gọi LLM rewrite
        llmCalls = 0;
        var outOfScope = await askService.AskAsync(tenant.Id, new AskQuestionRequest
        {
            Question = "Khu trọ có hồ bơi trên sân thượng không?"
        });
        Assert.False(outOfScope.IsGrounded);
        Assert.Equal(0, llmCalls);
    }

    private sealed class TwoStepRewriteLlmGenerator(Func<string, string, string> responder) : ILlmGenerator
    {
        public string ProviderName => "FakeSmartLlm";

        public Task<LlmGenerateResult> GenerateAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default)
            => Task.FromResult(new LlmGenerateResult(true, responder(systemPrompt, userPrompt), "FakeSmartLlm"));
    }

    private sealed class NullEmbeddingClient : IEmbeddingClient
    {
        public string ModelName => "null-embed";
        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>(null);
        public Task<IReadOnlyList<float[]?>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<float[]?>>(texts.Select(_ => (float[]?)null).ToList());
    }
}
