using System.ComponentModel.DataAnnotations;

namespace RentalManagement.MobileApi.Rag.Models;

public class IngestTextRequest
{
    [Required(ErrorMessage = "Tiêu đề tài liệu không được để trống.")]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(50)]
    public string Category { get; set; } = "NOI_QUY";

    [Required(ErrorMessage = "Nội dung tài liệu không được để trống.")]
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// Chiến lược cắt đoạn: StructureAware (mặc định), Agentic, Recursive, FixedSize.
    /// </summary>
    public string? ChunkStrategy { get; set; }
}

public class UploadDocumentForm
{
    [Required(ErrorMessage = "Vui lòng chọn tệp nội quy (.docx, .pdf, .md, .txt).")]
    public IFormFile File { get; set; } = null!;

    [MaxLength(200)]
    public string? Title { get; set; }

    [MaxLength(50)]
    public string Category { get; set; } = "NOI_QUY";

    public string? ChunkStrategy { get; set; }
}

public class IngestDocumentResponse
{
    public long Id { get; set; }
    public long LandlordId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string SourceFileName { get; set; } = string.Empty;
    public string ChunkStrategy { get; set; } = string.Empty;
    public bool AgenticFallbackUsed { get; set; }
    public int Version { get; set; }
    public string Status { get; set; } = string.Empty;
    public int ChunkCount { get; set; }
    public int EmbeddedChunkCount { get; set; }
    public string EmbeddingModel { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class DocumentDetailResponse
{
    public long Id { get; set; }
    public long LandlordId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string SourceFileName { get; set; } = string.Empty;
    public string ChunkStrategy { get; set; } = string.Empty;
    public int Version { get; set; }
    public string Status { get; set; } = string.Empty;
    public string RawContent { get; set; } = string.Empty;
    public int ChunkCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<ChunkPreviewDto> Chunks { get; set; } = [];
}

public class ChunkPreviewDto
{
    public long Id { get; set; }
    public int ChunkIndex { get; set; }
    public string HeadingPath { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public int TokenEstimate { get; set; }
    public string EmbeddingModel { get; set; } = string.Empty;
    public int EmbeddingDimension { get; set; }
    public bool IsActive { get; set; }
}
