namespace RentalManagement.MobileApi.Rag.Models;

public static class RagDocumentStatuses
{
    public const string Active = "ACTIVE";
    public const string Archived = "ARCHIVED";
}

public static class ChunkStrategies
{
    public const string FixedSize = "FixedSize";
    public const string Recursive = "Recursive";
    public const string StructureAware = "StructureAware";
    public const string Agentic = "Agentic";
}

public class KnowledgeDocumentRecord
{
    public long Id { get; set; }
    public long LandlordId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = "NOI_QUY";
    public string SourceFileName { get; set; } = string.Empty;
    public string ChunkStrategy { get; set; } = ChunkStrategies.StructureAware;
    public int Version { get; set; } = 1;
    public string Status { get; set; } = RagDocumentStatuses.Active;
    public string RawContent { get; set; } = string.Empty;
    public int ChunkCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class KnowledgeChunkRecord
{
    public long Id { get; set; }
    public long DocumentId { get; set; }
    public long LandlordId { get; set; }
    public string DocumentTitle { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int DocumentVersion { get; set; } = 1;
    public int ChunkIndex { get; set; }
    public string HeadingPath { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string ParentContent { get; set; } = string.Empty;
    public int TokenEstimate { get; set; }
    public string EmbeddingModel { get; set; } = string.Empty;
    public int EmbeddingDimension { get; set; }
    public float[]? Embedding { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ChunkDraft
{
    public int ChunkIndex { get; set; }
    public string HeadingPath { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string ParentContent { get; set; } = string.Empty;
    public int TokenEstimate { get; set; }

    /// <summary>
    /// Slide 12: Chỉ embed HeadingPath + Content, không trộn metadata (LandlordId/Version/DocId).
    /// </summary>
    public string BuildEmbeddingText() =>
        string.IsNullOrWhiteSpace(HeadingPath)
            ? Content.Trim()
            : $"{HeadingPath.Trim()}\n{Content.Trim()}";
}

public class FtsCandidate
{
    public KnowledgeChunkRecord Chunk { get; set; } = new();
    public double Bm25Score { get; set; }
}

public class RagDocumentSummaryDto
{
    public long Id { get; set; }
    public long LandlordId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string SourceFileName { get; set; } = string.Empty;
    public string ChunkStrategy { get; set; } = string.Empty;
    public int Version { get; set; }
    public string Status { get; set; } = string.Empty;
    public int ChunkCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class RagStatsSummary
{
    public int ActiveDocuments { get; set; }
    public int ArchivedDocuments { get; set; }
    public int ActiveChunks { get; set; }
    public int EmbeddedChunks { get; set; }
    public string ConfiguredEmbeddingModel { get; set; } = string.Empty;
}

public class UnansweredQuestionRecord
{
    public long Id { get; set; }
    public long LandlordId { get; set; }
    public long? TenantId { get; set; }
    public string Question { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
