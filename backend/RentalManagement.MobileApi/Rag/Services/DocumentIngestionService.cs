using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Data;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Điều phối trọn vẹn RAG Pha 1 (Indexing):
/// Trích xuất văn bản -> Chunking (StructureAware / Agentic / Recursive / FixedSize)
/// -> Embedding (chỉ HeadingPath + Content) -> Lưu SQLite + FTS5 + Versioning theo LandlordId.
/// </summary>
public class DocumentIngestionService(
    RagVectorStore vectorStore,
    DocumentExtractor extractor,
    TextChunker textChunker,
    AgenticChunker agenticChunker,
    IEmbeddingClient embeddingClient,
    IOptions<RagOptions> ragOptions)
{
    private readonly RagOptions _ragOptions = ragOptions.Value;

    public async Task<IngestDocumentResponse> IngestTextAsync(
        long landlordId,
        string title,
        string category,
        string content,
        string sourceFileName = "manual-input.md",
        string? chunkStrategy = null,
        CancellationToken cancellationToken = default)
    {
        if (landlordId <= 0)
            throw new ArgumentException("LandlordId không hợp lệ.", nameof(landlordId));

        var normalizedContent = DocumentExtractor.NormalizeText(content);
        if (string.IsNullOrWhiteSpace(normalizedContent))
            throw new ArgumentException("Nội dung tài liệu không được để trống.", nameof(content));

        var strategy = ResolveStrategy(chunkStrategy);
        List<ChunkDraft> drafts;
        var agenticFallbackUsed = false;

        if (string.Equals(strategy, ChunkStrategies.Agentic, StringComparison.OrdinalIgnoreCase))
        {
            var (chunks, usedFallback) = await agenticChunker.ChunkAsync(
                normalizedContent,
                _ragOptions.ChunkMaxTokens,
                _ragOptions.ChunkOverlapRatio,
                cancellationToken);
            drafts = chunks;
            agenticFallbackUsed = usedFallback;
        }
        else
        {
            drafts = textChunker.Chunk(
                normalizedContent,
                strategy,
                _ragOptions.ChunkMaxTokens,
                _ragOptions.ChunkOverlapRatio);
        }

        if (drafts.Count == 0)
            throw new ArgumentException("Không thể tách đoạn từ nội dung tài liệu.");

        // Slide 12: CHỈ embed HeadingPath + Content, không trộn metadata LandlordId/Version/DocId.
        var embeddingInputs = drafts.Select(d => d.BuildEmbeddingText()).ToList();
        var embeddings = await embeddingClient.EmbedBatchAsync(embeddingInputs, cancellationToken);

        var chunkPayload = new List<(ChunkDraft Draft, float[]? Embedding, string EmbeddingModel)>(drafts.Count);
        var embeddedCount = 0;
        for (var i = 0; i < drafts.Count; i++)
        {
            var vec = i < embeddings.Count ? embeddings[i] : null;
            if (vec is { Length: > 0 })
                embeddedCount++;
            chunkPayload.Add((drafts[i], vec, embeddingClient.ModelName));
        }

        var effectiveStrategy = agenticFallbackUsed ? $"{ChunkStrategies.Agentic}->{ChunkStrategies.StructureAware}" : strategy;
        var saved = vectorStore.SaveDocumentWithChunks(
            landlordId,
            title,
            category,
            sourceFileName,
            effectiveStrategy,
            normalizedContent,
            chunkPayload);

        return new IngestDocumentResponse
        {
            Id = saved.Id,
            LandlordId = saved.LandlordId,
            Title = saved.Title,
            Category = saved.Category,
            SourceFileName = saved.SourceFileName,
            ChunkStrategy = saved.ChunkStrategy,
            AgenticFallbackUsed = agenticFallbackUsed,
            Version = saved.Version,
            Status = saved.Status,
            ChunkCount = saved.ChunkCount,
            EmbeddedChunkCount = embeddedCount,
            EmbeddingModel = embeddingClient.ModelName,
            CreatedAt = saved.CreatedAt
        };
    }

    public async Task<IngestDocumentResponse> IngestFileAsync(
        long landlordId,
        Stream fileStream,
        string fileName,
        string? title = null,
        string category = "NOI_QUY",
        string? chunkStrategy = null,
        CancellationToken cancellationToken = default)
    {
        var extractedText = await extractor.ExtractTextAsync(fileStream, fileName, cancellationToken);
        var effectiveTitle = string.IsNullOrWhiteSpace(title)
            ? Path.GetFileNameWithoutExtension(fileName)
            : title.Trim();

        return await IngestTextAsync(
            landlordId,
            effectiveTitle,
            category,
            extractedText,
            fileName,
            chunkStrategy,
            cancellationToken);
    }

    private string ResolveStrategy(string? requested)
    {
        var raw = string.IsNullOrWhiteSpace(requested) ? _ragOptions.ChunkStrategy : requested.Trim();
        return raw.ToLowerInvariant() switch
        {
            "fixedsize" => ChunkStrategies.FixedSize,
            "recursive" => ChunkStrategies.Recursive,
            "agentic" => ChunkStrategies.Agentic,
            _ => ChunkStrategies.StructureAware
        };
    }
}
