using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Data;

/// <summary>
/// Kho lưu trữ tài liệu & vector RAG trên SQLite (FTS5 + Embedding BLOB).
/// Đảm bảo cô lập cứng theo LandlordId bằng SQL WHERE, hỗ trợ Versioning (v1 -> v2 ARCHIVED) và chống Embedding Drift.
/// </summary>
public class RagVectorStore
{
    private static readonly Regex FtsTokenRegex = new(@"[\p{L}\p{N}]+", RegexOptions.Compiled);
    private readonly string _connectionString;

    public RagVectorStore(IConfiguration configuration)
        : this(configuration.GetConnectionString("DefaultConnection") ?? "Data Source=rental_mobile.db")
    {
    }

    public RagVectorStore(string connectionString)
    {
        _connectionString = connectionString;
        EnsureSchema();
    }

    private SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    private void EnsureSchema()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS KnowledgeDocuments (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LandlordId INTEGER NOT NULL,
                Title TEXT NOT NULL,
                Category TEXT NOT NULL DEFAULT 'NOI_QUY',
                SourceFileName TEXT NOT NULL DEFAULT '',
                ChunkStrategy TEXT NOT NULL DEFAULT 'StructureAware',
                Version INTEGER NOT NULL DEFAULT 1,
                Status TEXT NOT NULL DEFAULT 'ACTIVE',
                RawContent TEXT NOT NULL DEFAULT '',
                ChunkCount INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_KnowledgeDocuments_Landlord_Status
                ON KnowledgeDocuments(LandlordId, Status);

            CREATE TABLE IF NOT EXISTS KnowledgeChunks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                DocumentId INTEGER NOT NULL,
                LandlordId INTEGER NOT NULL,
                ChunkIndex INTEGER NOT NULL,
                HeadingPath TEXT NOT NULL DEFAULT '',
                Content TEXT NOT NULL,
                ParentContent TEXT NOT NULL DEFAULT '',
                TokenEstimate INTEGER NOT NULL DEFAULT 0,
                EmbeddingModel TEXT NOT NULL DEFAULT '',
                EmbeddingDimension INTEGER NOT NULL DEFAULT 0,
                EmbeddingBlob BLOB NULL,
                IsActive INTEGER NOT NULL DEFAULT 1,
                FOREIGN KEY (DocumentId) REFERENCES KnowledgeDocuments(Id) ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS IX_KnowledgeChunks_Landlord_Active
                ON KnowledgeChunks(LandlordId, IsActive);

            CREATE INDEX IF NOT EXISTS IX_KnowledgeChunks_DocumentId
                ON KnowledgeChunks(DocumentId);

            CREATE VIRTUAL TABLE IF NOT EXISTS KnowledgeChunksFts USING fts5(
                HeadingPath,
                Content,
                tokenize='unicode61'
            );

            CREATE TABLE IF NOT EXISTS RagUnansweredQuestions (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LandlordId INTEGER NOT NULL,
                TenantId INTEGER NULL,
                Question TEXT NOT NULL,
                Reason TEXT NOT NULL DEFAULT '',
                CreatedAt TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_RagUnanswered_Landlord
                ON RagUnansweredQuestions(LandlordId, CreatedAt DESC);

            CREATE TABLE IF NOT EXISTS RagChatHistory (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LandlordId INTEGER NOT NULL,
                TenantId INTEGER NOT NULL,
                Question TEXT NOT NULL,
                Answer TEXT NOT NULL,
                Provider TEXT NOT NULL DEFAULT '',
                LatencyMs INTEGER NOT NULL DEFAULT 0,
                CacheHit INTEGER NOT NULL DEFAULT 0,
                CitationsJson TEXT NOT NULL DEFAULT '[]',
                CreatedAt TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_RagChatHistory_Scope
                ON RagChatHistory(LandlordId, TenantId, CreatedAt DESC);
            """;
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Lưu tài liệu mới kèm danh sách chunk và vector trong 1 transaction.
    /// Nếu chủ trọ đã có tài liệu trùng Title -> tự động tăng Version, chuyển bản cũ sang ARCHIVED và xóa chunk cũ khỏi FTS5.
    /// </summary>
    public KnowledgeDocumentRecord SaveDocumentWithChunks(
        long landlordId,
        string title,
        string category,
        string sourceFileName,
        string chunkStrategy,
        string rawContent,
        IReadOnlyList<(ChunkDraft Draft, float[]? Embedding, string EmbeddingModel)> chunks)
    {
        if (landlordId <= 0)
            throw new ArgumentException("LandlordId phải lớn hơn 0.", nameof(landlordId));

        var normalizedTitle = title.Trim();
        if (string.IsNullOrWhiteSpace(normalizedTitle))
            throw new ArgumentException("Tiêu đề tài liệu không được để trống.", nameof(title));

        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();

        var nextVersion = 1;
        var previousActiveIds = new List<long>();

        using (var verCmd = conn.CreateCommand())
        {
            verCmd.Transaction = tx;
            verCmd.CommandText = """
                SELECT Id, Version, Status
                FROM KnowledgeDocuments
                WHERE LandlordId = $landlordId
                  AND lower(trim(Title)) = lower(trim($title));
                """;
            verCmd.Parameters.AddWithValue("$landlordId", landlordId);
            verCmd.Parameters.AddWithValue("$title", normalizedTitle);

            using var reader = verCmd.ExecuteReader();
            var maxVersion = 0;
            while (reader.Read())
            {
                var docId = reader.GetInt64(0);
                var ver = reader.GetInt32(1);
                var status = reader.GetString(2);
                if (ver > maxVersion)
                    maxVersion = ver;
                if (string.Equals(status, RagDocumentStatuses.Active, StringComparison.OrdinalIgnoreCase))
                    previousActiveIds.Add(docId);
            }
            nextVersion = maxVersion + 1;
        }

        foreach (var oldDocId in previousActiveIds)
        {
            using var delFts = conn.CreateCommand();
            delFts.Transaction = tx;
            delFts.CommandText = """
                DELETE FROM KnowledgeChunksFts
                WHERE rowid IN (SELECT Id FROM KnowledgeChunks WHERE DocumentId = $docId);
                """;
            delFts.Parameters.AddWithValue("$docId", oldDocId);
            delFts.ExecuteNonQuery();

            using var deactivateChunks = conn.CreateCommand();
            deactivateChunks.Transaction = tx;
            deactivateChunks.CommandText = "UPDATE KnowledgeChunks SET IsActive = 0 WHERE DocumentId = $docId;";
            deactivateChunks.Parameters.AddWithValue("$docId", oldDocId);
            deactivateChunks.ExecuteNonQuery();

            using var archiveDoc = conn.CreateCommand();
            archiveDoc.Transaction = tx;
            archiveDoc.CommandText = "UPDATE KnowledgeDocuments SET Status = $archived WHERE Id = $docId;";
            archiveDoc.Parameters.AddWithValue("$archived", RagDocumentStatuses.Archived);
            archiveDoc.Parameters.AddWithValue("$docId", oldDocId);
            archiveDoc.ExecuteNonQuery();
        }

        var createdAt = DateTime.UtcNow;
        long newDocId;
        using (var insertDoc = conn.CreateCommand())
        {
            insertDoc.Transaction = tx;
            insertDoc.CommandText = """
                INSERT INTO KnowledgeDocuments
                    (LandlordId, Title, Category, SourceFileName, ChunkStrategy, Version, Status, RawContent, ChunkCount, CreatedAt)
                VALUES
                    ($landlordId, $title, $category, $sourceFileName, $chunkStrategy, $version, $status, $rawContent, $chunkCount, $createdAt);
                SELECT last_insert_rowid();
                """;
            insertDoc.Parameters.AddWithValue("$landlordId", landlordId);
            insertDoc.Parameters.AddWithValue("$title", normalizedTitle);
            insertDoc.Parameters.AddWithValue("$category", string.IsNullOrWhiteSpace(category) ? "NOI_QUY" : category.Trim());
            insertDoc.Parameters.AddWithValue("$sourceFileName", sourceFileName.Trim());
            insertDoc.Parameters.AddWithValue("$chunkStrategy", chunkStrategy);
            insertDoc.Parameters.AddWithValue("$version", nextVersion);
            insertDoc.Parameters.AddWithValue("$status", RagDocumentStatuses.Active);
            insertDoc.Parameters.AddWithValue("$rawContent", rawContent);
            insertDoc.Parameters.AddWithValue("$chunkCount", chunks.Count);
            insertDoc.Parameters.AddWithValue("$createdAt", createdAt.ToString("O", CultureInfo.InvariantCulture));
            newDocId = (long)insertDoc.ExecuteScalar()!;
        }

        foreach (var (draft, embedding, embeddingModel) in chunks)
        {
            long chunkId;
            using (var insertChunk = conn.CreateCommand())
            {
                insertChunk.Transaction = tx;
                insertChunk.CommandText = """
                    INSERT INTO KnowledgeChunks
                        (DocumentId, LandlordId, ChunkIndex, HeadingPath, Content, ParentContent, TokenEstimate, EmbeddingModel, EmbeddingDimension, EmbeddingBlob, IsActive)
                    VALUES
                        ($docId, $landlordId, $chunkIndex, $headingPath, $content, $parentContent, $tokenEstimate, $embeddingModel, $embeddingDim, $embeddingBlob, 1);
                    SELECT last_insert_rowid();
                    """;
                insertChunk.Parameters.AddWithValue("$docId", newDocId);
                insertChunk.Parameters.AddWithValue("$landlordId", landlordId);
                insertChunk.Parameters.AddWithValue("$chunkIndex", draft.ChunkIndex);
                insertChunk.Parameters.AddWithValue("$headingPath", draft.HeadingPath);
                insertChunk.Parameters.AddWithValue("$content", draft.Content);
                insertChunk.Parameters.AddWithValue("$parentContent", draft.ParentContent);
                insertChunk.Parameters.AddWithValue("$tokenEstimate", draft.TokenEstimate);
                insertChunk.Parameters.AddWithValue("$embeddingModel", embedding is { Length: > 0 } ? embeddingModel : string.Empty);
                insertChunk.Parameters.AddWithValue("$embeddingDim", embedding?.Length ?? 0);
                insertChunk.Parameters.AddWithValue("$embeddingBlob",
                    embedding is { Length: > 0 } ? SerializeEmbedding(embedding) : DBNull.Value);

                chunkId = (long)insertChunk.ExecuteScalar()!;
            }

            using var insertFts = conn.CreateCommand();
            insertFts.Transaction = tx;
            insertFts.CommandText = """
                INSERT INTO KnowledgeChunksFts (rowid, HeadingPath, Content)
                VALUES ($chunkId, $headingPath, $content);
                """;
            insertFts.Parameters.AddWithValue("$chunkId", chunkId);
            insertFts.Parameters.AddWithValue("$headingPath", draft.HeadingPath);
            insertFts.Parameters.AddWithValue("$content", draft.Content);
            insertFts.ExecuteNonQuery();
        }

        tx.Commit();

        return new KnowledgeDocumentRecord
        {
            Id = newDocId,
            LandlordId = landlordId,
            Title = normalizedTitle,
            Category = string.IsNullOrWhiteSpace(category) ? "NOI_QUY" : category.Trim(),
            SourceFileName = sourceFileName.Trim(),
            ChunkStrategy = chunkStrategy,
            Version = nextVersion,
            Status = RagDocumentStatuses.Active,
            RawContent = rawContent,
            ChunkCount = chunks.Count,
            CreatedAt = createdAt
        };
    }

    public List<RagDocumentSummaryDto> GetDocuments(long landlordId, bool includeArchived = false)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = includeArchived
            ? """
              SELECT Id, LandlordId, Title, Category, SourceFileName, ChunkStrategy, Version, Status, ChunkCount, CreatedAt
              FROM KnowledgeDocuments
              WHERE LandlordId = $landlordId
              ORDER BY CreatedAt DESC, Id DESC;
              """
            : """
              SELECT Id, LandlordId, Title, Category, SourceFileName, ChunkStrategy, Version, Status, ChunkCount, CreatedAt
              FROM KnowledgeDocuments
              WHERE LandlordId = $landlordId AND Status = 'ACTIVE'
              ORDER BY CreatedAt DESC, Id DESC;
              """;
        cmd.Parameters.AddWithValue("$landlordId", landlordId);

        var result = new List<RagDocumentSummaryDto>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new RagDocumentSummaryDto
            {
                Id = reader.GetInt64(0),
                LandlordId = reader.GetInt64(1),
                Title = reader.GetString(2),
                Category = reader.GetString(3),
                SourceFileName = reader.GetString(4),
                ChunkStrategy = reader.GetString(5),
                Version = reader.GetInt32(6),
                Status = reader.GetString(7),
                ChunkCount = reader.GetInt32(8),
                CreatedAt = DateTime.Parse(reader.GetString(9), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            });
        }
        return result;
    }

    public KnowledgeDocumentRecord? GetDocumentById(long landlordId, long documentId)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, LandlordId, Title, Category, SourceFileName, ChunkStrategy, Version, Status, RawContent, ChunkCount, CreatedAt
            FROM KnowledgeDocuments
            WHERE Id = $id AND LandlordId = $landlordId
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$id", documentId);
        cmd.Parameters.AddWithValue("$landlordId", landlordId);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;

        return new KnowledgeDocumentRecord
        {
            Id = reader.GetInt64(0),
            LandlordId = reader.GetInt64(1),
            Title = reader.GetString(2),
            Category = reader.GetString(3),
            SourceFileName = reader.GetString(4),
            ChunkStrategy = reader.GetString(5),
            Version = reader.GetInt32(6),
            Status = reader.GetString(7),
            RawContent = reader.GetString(8),
            ChunkCount = reader.GetInt32(9),
            CreatedAt = DateTime.Parse(reader.GetString(10), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
        };
    }

    public List<KnowledgeChunkRecord> GetChunksByDocument(long landlordId, long documentId)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT c.Id, c.DocumentId, c.LandlordId, d.Title, d.Category, d.Version,
                   c.ChunkIndex, c.HeadingPath, c.Content, c.ParentContent, c.TokenEstimate,
                   c.EmbeddingModel, c.EmbeddingDimension, c.IsActive
            FROM KnowledgeChunks c
            JOIN KnowledgeDocuments d ON d.Id = c.DocumentId
            WHERE c.DocumentId = $docId AND c.LandlordId = $landlordId
            ORDER BY c.ChunkIndex ASC;
            """;
        cmd.Parameters.AddWithValue("$docId", documentId);
        cmd.Parameters.AddWithValue("$landlordId", landlordId);

        var result = new List<KnowledgeChunkRecord>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new KnowledgeChunkRecord
            {
                Id = reader.GetInt64(0),
                DocumentId = reader.GetInt64(1),
                LandlordId = reader.GetInt64(2),
                DocumentTitle = reader.GetString(3),
                Category = reader.GetString(4),
                DocumentVersion = reader.GetInt32(5),
                ChunkIndex = reader.GetInt32(6),
                HeadingPath = reader.GetString(7),
                Content = reader.GetString(8),
                ParentContent = reader.GetString(9),
                TokenEstimate = reader.GetInt32(10),
                EmbeddingModel = reader.GetString(11),
                EmbeddingDimension = reader.GetInt32(12),
                IsActive = reader.GetInt32(13) == 1
            });
        }
        return result;
    }

    /// <summary>
    /// Xóa hoàn toàn tài liệu thuộc LandlordId cùng toàn bộ vector chunk và chỉ mục FTS5 liên quan.
    /// </summary>
    public bool DeleteDocument(long landlordId, long documentId)
    {
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();

        using (var verifyCmd = conn.CreateCommand())
        {
            verifyCmd.Transaction = tx;
            verifyCmd.CommandText = "SELECT 1 FROM KnowledgeDocuments WHERE Id = $id AND LandlordId = $landlordId LIMIT 1;";
            verifyCmd.Parameters.AddWithValue("$id", documentId);
            verifyCmd.Parameters.AddWithValue("$landlordId", landlordId);
            if (verifyCmd.ExecuteScalar() is null)
                return false;
        }

        using (var delFts = conn.CreateCommand())
        {
            delFts.Transaction = tx;
            delFts.CommandText = """
                DELETE FROM KnowledgeChunksFts
                WHERE rowid IN (SELECT Id FROM KnowledgeChunks WHERE DocumentId = $docId AND LandlordId = $landlordId);
                """;
            delFts.Parameters.AddWithValue("$docId", documentId);
            delFts.Parameters.AddWithValue("$landlordId", landlordId);
            delFts.ExecuteNonQuery();
        }

        using (var delChunks = conn.CreateCommand())
        {
            delChunks.Transaction = tx;
            delChunks.CommandText = "DELETE FROM KnowledgeChunks WHERE DocumentId = $docId AND LandlordId = $landlordId;";
            delChunks.Parameters.AddWithValue("$docId", documentId);
            delChunks.Parameters.AddWithValue("$landlordId", landlordId);
            delChunks.ExecuteNonQuery();
        }

        using (var delDoc = conn.CreateCommand())
        {
            delDoc.Transaction = tx;
            delDoc.CommandText = "DELETE FROM KnowledgeDocuments WHERE Id = $docId AND LandlordId = $landlordId;";
            delDoc.Parameters.AddWithValue("$docId", documentId);
            delDoc.Parameters.AddWithValue("$landlordId", landlordId);
            delDoc.ExecuteNonQuery();
        }

        tx.Commit();
        return true;
    }

    /// <summary>
    /// Tìm kiếm từ khóa BM25 trên SQLite FTS5, lọc cứng theo LandlordId và chỉ lấy bản ACTIVE.
    /// </summary>
    public List<FtsCandidate> SearchFts(long landlordId, string query, int limit = 20)
    {
        var ftsQuery = BuildSafeFtsQuery(query);
        if (string.IsNullOrEmpty(ftsQuery))
            return [];

        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT c.Id, c.DocumentId, c.LandlordId, d.Title, d.Category, d.Version,
                   c.ChunkIndex, c.HeadingPath, c.Content, c.ParentContent, c.TokenEstimate,
                   c.EmbeddingModel, c.EmbeddingDimension, bm25(KnowledgeChunksFts) AS RankScore
            FROM KnowledgeChunksFts f
            JOIN KnowledgeChunks c ON c.Id = f.rowid
            JOIN KnowledgeDocuments d ON d.Id = c.DocumentId
            WHERE KnowledgeChunksFts MATCH $query
              AND c.LandlordId = $landlordId
              AND c.IsActive = 1
              AND d.Status = 'ACTIVE'
            ORDER BY RankScore ASC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$query", ftsQuery);
        cmd.Parameters.AddWithValue("$landlordId", landlordId);
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 100));

        var list = new List<FtsCandidate>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new FtsCandidate
            {
                Chunk = new KnowledgeChunkRecord
                {
                    Id = reader.GetInt64(0),
                    DocumentId = reader.GetInt64(1),
                    LandlordId = reader.GetInt64(2),
                    DocumentTitle = reader.GetString(3),
                    Category = reader.GetString(4),
                    DocumentVersion = reader.GetInt32(5),
                    ChunkIndex = reader.GetInt32(6),
                    HeadingPath = reader.GetString(7),
                    Content = reader.GetString(8),
                    ParentContent = reader.GetString(9),
                    TokenEstimate = reader.GetInt32(10),
                    EmbeddingModel = reader.GetString(11),
                    EmbeddingDimension = reader.GetInt32(12),
                    IsActive = true
                },
                Bm25Score = reader.GetDouble(13)
            });
        }
        return list;
    }

    /// <summary>
    /// Lấy các chunk ACTIVE đã có embedding đúng model cho LandlordId (chống Embedding Drift & rò rỉ chéo).
    /// </summary>
    public List<KnowledgeChunkRecord> GetActiveEmbeddedChunks(long landlordId, string embeddingModel)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT c.Id, c.DocumentId, c.LandlordId, d.Title, d.Category, d.Version,
                   c.ChunkIndex, c.HeadingPath, c.Content, c.ParentContent, c.TokenEstimate,
                   c.EmbeddingModel, c.EmbeddingDimension, c.EmbeddingBlob
            FROM KnowledgeChunks c
            JOIN KnowledgeDocuments d ON d.Id = c.DocumentId
            WHERE c.LandlordId = $landlordId
              AND c.IsActive = 1
              AND d.Status = 'ACTIVE'
              AND c.EmbeddingModel = $embeddingModel
              AND c.EmbeddingDimension > 0
              AND c.EmbeddingBlob IS NOT NULL;
            """;
        cmd.Parameters.AddWithValue("$landlordId", landlordId);
        cmd.Parameters.AddWithValue("$embeddingModel", embeddingModel);

        var list = new List<KnowledgeChunkRecord>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var dim = reader.GetInt32(12);
            var blob = (byte[])reader.GetValue(13);
            if (blob.Length != dim * sizeof(float))
                continue;

            list.Add(new KnowledgeChunkRecord
            {
                Id = reader.GetInt64(0),
                DocumentId = reader.GetInt64(1),
                LandlordId = reader.GetInt64(2),
                DocumentTitle = reader.GetString(3),
                Category = reader.GetString(4),
                DocumentVersion = reader.GetInt32(5),
                ChunkIndex = reader.GetInt32(6),
                HeadingPath = reader.GetString(7),
                Content = reader.GetString(8),
                ParentContent = reader.GetString(9),
                TokenEstimate = reader.GetInt32(10),
                EmbeddingModel = reader.GetString(11),
                EmbeddingDimension = dim,
                Embedding = DeserializeEmbedding(blob),
                IsActive = true
            });
        }
        return list;
    }

    public RagStatsSummary GetStats(long landlordId, string configuredEmbeddingModel)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM KnowledgeDocuments WHERE LandlordId = $landlordId AND Status = 'ACTIVE'),
                (SELECT COUNT(*) FROM KnowledgeDocuments WHERE LandlordId = $landlordId AND Status = 'ARCHIVED'),
                (SELECT COUNT(*) FROM KnowledgeChunks c JOIN KnowledgeDocuments d ON d.Id = c.DocumentId
                 WHERE c.LandlordId = $landlordId AND c.IsActive = 1 AND d.Status = 'ACTIVE'),
                (SELECT COUNT(*) FROM KnowledgeChunks c JOIN KnowledgeDocuments d ON d.Id = c.DocumentId
                 WHERE c.LandlordId = $landlordId AND c.IsActive = 1 AND d.Status = 'ACTIVE'
                   AND c.EmbeddingModel = $model AND c.EmbeddingDimension > 0
                   AND length(c.EmbeddingBlob) = c.EmbeddingDimension * 4);
            """;
        cmd.Parameters.AddWithValue("$landlordId", landlordId);
        cmd.Parameters.AddWithValue("$model", configuredEmbeddingModel);

        using var reader = cmd.ExecuteReader();
        reader.Read();
        return new RagStatsSummary
        {
            ActiveDocuments = reader.GetInt32(0),
            ArchivedDocuments = reader.GetInt32(1),
            ActiveChunks = reader.GetInt32(2),
            EmbeddedChunks = reader.GetInt32(3),
            ConfiguredEmbeddingModel = configuredEmbeddingModel
        };
    }

    public void LogUnansweredQuestion(long landlordId, long? tenantId, string question, string reason)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO RagUnansweredQuestions (LandlordId, TenantId, Question, Reason, CreatedAt)
            VALUES ($landlordId, $tenantId, $question, $reason, $createdAt);
            """;
        cmd.Parameters.AddWithValue("$landlordId", landlordId);
        cmd.Parameters.AddWithValue("$tenantId", tenantId.HasValue ? tenantId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$question", question.Trim());
        cmd.Parameters.AddWithValue("$reason", reason.Trim());
        cmd.Parameters.AddWithValue("$createdAt", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        cmd.ExecuteNonQuery();
    }

    public List<UnansweredQuestionRecord> GetUnansweredQuestions(long landlordId, int limit = 50)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, LandlordId, TenantId, Question, Reason, CreatedAt
            FROM RagUnansweredQuestions
            WHERE LandlordId = $landlordId
            ORDER BY CreatedAt DESC, Id DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$landlordId", landlordId);
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 200));

        var list = new List<UnansweredQuestionRecord>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new UnansweredQuestionRecord
            {
                Id = reader.GetInt64(0),
                LandlordId = reader.GetInt64(1),
                TenantId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
                Question = reader.GetString(3),
                Reason = reader.GetString(4),
                CreatedAt = DateTime.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            });
        }
        return list;
    }

    /// <summary>
    /// Sinh khóa phiên bản nội quy tất định theo LandlordId (dùng cho Redis key rag:ans:{LandlordId}:{Version}:{Hash}).
    /// </summary>
    public string GetActivePolicyVersion(long landlordId)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(*), COALESCE(MAX(Id), 0), COALESCE(SUM(Version), 0)
            FROM KnowledgeDocuments
            WHERE LandlordId = $landlordId AND Status = 'ACTIVE';
            """;
        cmd.Parameters.AddWithValue("$landlordId", landlordId);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return "v0";

        var count = reader.GetInt32(0);
        if (count == 0)
            return "v0";

        var maxId = reader.GetInt64(1);
        var versionSum = reader.GetInt64(2);
        return $"v{count}-{maxId}-{versionSum}";
    }

    public long SaveChatTurn(
        long landlordId,
        long tenantId,
        string question,
        string answer,
        string provider,
        long latencyMs,
        bool cacheHit,
        IReadOnlyList<RagCitationDto> citations)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO RagChatHistory
                (LandlordId, TenantId, Question, Answer, Provider, LatencyMs, CacheHit, CitationsJson, CreatedAt)
            VALUES
                ($landlordId, $tenantId, $question, $answer, $provider, $latencyMs, $cacheHit, $citationsJson, $createdAt);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$landlordId", landlordId);
        cmd.Parameters.AddWithValue("$tenantId", tenantId);
        cmd.Parameters.AddWithValue("$question", question.Trim());
        cmd.Parameters.AddWithValue("$answer", answer.Trim());
        cmd.Parameters.AddWithValue("$provider", provider);
        cmd.Parameters.AddWithValue("$latencyMs", Math.Max(0, latencyMs));
        cmd.Parameters.AddWithValue("$cacheHit", cacheHit ? 1 : 0);
        cmd.Parameters.AddWithValue("$citationsJson", JsonSerializer.Serialize(citations));
        cmd.Parameters.AddWithValue("$createdAt", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        return (long)cmd.ExecuteScalar()!;
    }

    public List<ChatHistoryItemDto> GetChatHistory(long landlordId, long tenantId, int limit = 30)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, Question, Answer, Provider, LatencyMs, CacheHit, CitationsJson, CreatedAt
            FROM RagChatHistory
            WHERE LandlordId = $landlordId AND TenantId = $tenantId
            ORDER BY CreatedAt DESC, Id DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$landlordId", landlordId);
        cmd.Parameters.AddWithValue("$tenantId", tenantId);
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 100));

        var list = new List<ChatHistoryItemDto>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var citationsRaw = reader.GetString(6);
            List<RagCitationDto> citations;
            try
            {
                citations = JsonSerializer.Deserialize<List<RagCitationDto>>(citationsRaw) ?? [];
            }
            catch (JsonException)
            {
                citations = [];
            }

            list.Add(new ChatHistoryItemDto
            {
                Id = reader.GetInt64(0),
                Question = reader.GetString(1),
                Answer = reader.GetString(2),
                Provider = reader.GetString(3),
                LatencyMs = reader.GetInt64(4),
                CacheHit = reader.GetInt32(5) == 1,
                Citations = citations,
                CreatedAt = DateTime.Parse(reader.GetString(7), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            });
        }
        return list;
    }

    public int ClearChatHistory(long landlordId, long tenantId)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            DELETE FROM RagChatHistory
            WHERE LandlordId = $landlordId AND TenantId = $tenantId;
            """;
        cmd.Parameters.AddWithValue("$landlordId", landlordId);
        cmd.Parameters.AddWithValue("$tenantId", tenantId);
        return cmd.ExecuteNonQuery();
    }

    public static byte[] SerializeEmbedding(float[] vector)
    {
        var bytes = new byte[vector.Length * sizeof(float)];
        Buffer.BlockCopy(vector, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    public static float[] DeserializeEmbedding(byte[] bytes)
    {
        var vector = new float[bytes.Length / sizeof(float)];
        Buffer.BlockCopy(bytes, 0, vector, 0, bytes.Length);
        return vector;
    }

    public static string BuildSafeFtsQuery(string rawQuery)
    {
        if (string.IsNullOrWhiteSpace(rawQuery))
            return string.Empty;

        var tokens = FtsTokenRegex.Matches(rawQuery)
            .Select(m => m.Value.Trim())
            .Where(t => t.Length >= 2)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(12)
            .Select(t => $"\"{t}\"")
            .ToList();

        return tokens.Count == 0 ? string.Empty : string.Join(" OR ", tokens);
    }
}
