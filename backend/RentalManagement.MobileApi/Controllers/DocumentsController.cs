using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Rag.Data;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;

namespace RentalManagement.MobileApi.Controllers;

/// <summary>
/// Quản lý Kho nội quy RAG dành riêng cho Chủ trọ (LANDLORD).
/// Mọi thao tác đều cô lập cứng theo LandlordId từ JWT token.
/// </summary>
[ApiController]
[Authorize(Roles = UserRoles.Landlord)]
[Route("api/rag/documents")]
public class DocumentsController(
    RagVectorStore vectorStore,
    DocumentIngestionService ingestionService,
    IEmbeddingClient embeddingClient,
    RagResponseCache? responseCache = null,
    RedisRagCacheService? redisCache = null) : ControllerBase
{
    [HttpGet]
    public ActionResult<ApiResponse<List<RagDocumentSummaryDto>>> List([FromQuery] bool includeArchived = false)
    {
        var landlordId = ResolveLandlordId();
        var docs = vectorStore.GetDocuments(landlordId, includeArchived);
        return Ok(ApiResponse<List<RagDocumentSummaryDto>>.Ok(docs));
    }

    [HttpGet("{id:long}")]
    public ActionResult<ApiResponse<DocumentDetailResponse>> GetById(long id)
    {
        var landlordId = ResolveLandlordId();
        var doc = vectorStore.GetDocumentById(landlordId, id);
        if (doc is null)
            return NotFound(ApiResponse<DocumentDetailResponse>.Fail("Không tìm thấy tài liệu nội quy.", 404));

        var chunks = vectorStore.GetChunksByDocument(landlordId, id)
            .Select(c => new ChunkPreviewDto
            {
                Id = c.Id,
                ChunkIndex = c.ChunkIndex,
                HeadingPath = c.HeadingPath,
                Content = c.Content,
                TokenEstimate = c.TokenEstimate,
                EmbeddingModel = c.EmbeddingModel,
                EmbeddingDimension = c.EmbeddingDimension,
                IsActive = c.IsActive
            })
            .ToList();

        return Ok(ApiResponse<DocumentDetailResponse>.Ok(new DocumentDetailResponse
        {
            Id = doc.Id,
            LandlordId = doc.LandlordId,
            Title = doc.Title,
            Category = doc.Category,
            SourceFileName = doc.SourceFileName,
            ChunkStrategy = doc.ChunkStrategy,
            Version = doc.Version,
            Status = doc.Status,
            RawContent = doc.RawContent,
            ChunkCount = doc.ChunkCount,
            CreatedAt = doc.CreatedAt,
            Chunks = chunks
        }));
    }

    [HttpGet("stats")]
    public ActionResult<ApiResponse<RagStatsSummary>> GetStats()
    {
        var landlordId = ResolveLandlordId();
        var stats = vectorStore.GetStats(landlordId, embeddingClient.ModelName);
        return Ok(ApiResponse<RagStatsSummary>.Ok(stats));
    }

    [HttpGet("unanswered")]
    public ActionResult<ApiResponse<List<UnansweredQuestionRecord>>> GetUnanswered([FromQuery] int limit = 50)
    {
        var landlordId = ResolveLandlordId();
        var items = vectorStore.GetUnansweredQuestions(landlordId, limit);
        return Ok(ApiResponse<List<UnansweredQuestionRecord>>.Ok(items));
    }

    [HttpPost("text")]
    public async Task<ActionResult<ApiResponse<IngestDocumentResponse>>> IngestText(
        [FromBody] IngestTextRequest request,
        CancellationToken cancellationToken)
    {
        var landlordId = ResolveLandlordId();
        var previousVersion = vectorStore.GetActivePolicyVersion(landlordId);
        var result = await ingestionService.IngestTextAsync(
            landlordId,
            request.Title,
            request.Category,
            request.Content,
            sourceFileName: "manual-input.md",
            chunkStrategy: request.ChunkStrategy,
            cancellationToken: cancellationToken);
        await InvalidatePolicyCacheAsync(landlordId, previousVersion);

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<IngestDocumentResponse>.Ok(result, "Nạp và lập chỉ mục tài liệu nội quy thành công.", 201));
    }

    [HttpPost("upload")]
    [RequestSizeLimit(DocumentExtractor.MaxFileSizeBytes)]
    public async Task<ActionResult<ApiResponse<IngestDocumentResponse>>> UploadFile(
        [FromForm] UploadDocumentForm form,
        CancellationToken cancellationToken)
    {
        if (form.File is null || form.File.Length == 0)
            return BadRequest(ApiResponse<IngestDocumentResponse>.Fail("Vui lòng chọn tệp nội quy hợp lệ.", 400));

        var landlordId = ResolveLandlordId();
        var previousVersion = vectorStore.GetActivePolicyVersion(landlordId);
        await using var stream = form.File.OpenReadStream();
        var result = await ingestionService.IngestFileAsync(
            landlordId,
            stream,
            form.File.FileName,
            form.Title,
            form.Category,
            form.ChunkStrategy,
            cancellationToken);
        await InvalidatePolicyCacheAsync(landlordId, previousVersion);

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<IngestDocumentResponse>.Ok(result, "Tải lên và lập chỉ mục tệp nội quy thành công.", 201));
    }

    [HttpDelete("{id:long}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(long id)
    {
        var landlordId = ResolveLandlordId();
        var previousVersion = vectorStore.GetActivePolicyVersion(landlordId);
        var deleted = vectorStore.DeleteDocument(landlordId, id);
        if (!deleted)
            return NotFound(ApiResponse<object>.Fail("Không tìm thấy tài liệu nội quy để xóa.", 404));

        await InvalidatePolicyCacheAsync(landlordId, previousVersion);

        return Ok(ApiResponse<object>.Ok(null, "Đã xóa hoàn toàn tài liệu cùng chỉ mục vector & FTS5."));
    }

    private async Task InvalidatePolicyCacheAsync(long landlordId, string previousVersion)
    {
        if (vectorStore.GetActivePolicyVersion(landlordId) == previousVersion) return;
        responseCache?.InvalidateLandlord(landlordId);
        if (redisCache is not null)
            await redisCache.InvalidatePolicyVersionAsync(landlordId, previousVersion);
    }

    private long ResolveLandlordId()
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (!user.IsLandlord || !user.LandlordId.HasValue || user.LandlordId.Value <= 0)
            throw new UnauthorizedAccessException("Chỉ Chủ trọ hợp lệ mới được quản lý kho nội quy RAG.");
        return user.LandlordId.Value;
    }
}
