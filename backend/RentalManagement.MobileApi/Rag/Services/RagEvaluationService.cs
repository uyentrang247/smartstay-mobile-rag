using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Data;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Chạy thực nghiệm đánh giá RAG có kiểm soát trên SQLite tạm (không đụng DB thật):
/// Cố định 3 bộ nội quy & Golden Dataset >= 30 câu tiếng Việt, chỉ đổi đúng 1 biến mỗi lượt
/// (chiến lược Chunking hoặc bật/tắt Two-Stage Reranking) để xuất bảng số liệu thật.
/// </summary>
public class RagEvaluationService(
    TextChunker textChunker,
    AgenticChunker agenticChunker,
    IEmbeddingClient embeddingClient,
    RerankerService rerankerService,
    QueryRouter queryRouter,
    AnswerVerifier answerVerifier,
    IOptions<RagOptions> ragOptions,
    ILogger<RagEvaluationService> logger,
    ILlmGenerator? llmGenerator = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly (string Key, long LandlordId, string Title, string FileName)[] SamplePolicies =
    [
        ("an", 1, "Nội quy Khu trọ An (2026)", "noi-quy-khu-tro-an.md"),
        ("binh", 2, "Nội quy Khu trọ Bình (2026)", "noi-quy-khu-tro-binh.md"),
        ("chi", 3, "Nội quy Khu trọ Chi (2026)", "noi-quy-khu-tro-chi.md")
    ];

    private static readonly string[] DefaultStrategies =
    [
        ChunkStrategies.FixedSize,
        ChunkStrategies.Recursive,
        ChunkStrategies.StructureAware,
        ChunkStrategies.Agentic
    ];

    public string ResolveKnowledgeDir(string? overrideDir = null)
    {
        if (!string.IsNullOrWhiteSpace(overrideDir) && Directory.Exists(overrideDir))
            return overrideDir;

        var baseOutput = Path.Combine(AppContext.BaseDirectory, "Rag", "Knowledge");
        if (Directory.Exists(baseOutput))
            return baseOutput;

        var current = Path.Combine(Directory.GetCurrentDirectory(), "Rag", "Knowledge");
        if (Directory.Exists(current))
            return current;

        throw new DirectoryNotFoundException("Không tìm thấy thư mục Rag/Knowledge chứa bộ dữ liệu mẫu.");
    }

    public List<GoldenQuestionItem> LoadGoldenDataset(string? knowledgeDir = null)
    {
        var dir = ResolveKnowledgeDir(knowledgeDir);
        var path = Path.Combine(dir, "golden-dataset.json");
        if (!File.Exists(path))
            throw new FileNotFoundException("Không tìm thấy file golden-dataset.json.", path);

        var json = File.ReadAllText(path);
        var items = JsonSerializer.Deserialize<List<GoldenQuestionItem>>(json, JsonOptions) ?? [];
        return items;
    }

    public GoldenDatasetSummary GetDatasetSummary(string? knowledgeDir = null)
    {
        var items = LoadGoldenDataset(knowledgeDir);
        return new GoldenDatasetSummary
        {
            TotalQuestions = items.Count,
            AnswerableQuestions = items.Count(i => !i.ShouldRefuse),
            RefusalQuestions = items.Count(i => i.ShouldRefuse),
            ByCategory = items.GroupBy(i => i.Category, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase),
            ByLandlord = items.GroupBy(i => i.LandlordKey, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase)
        };
    }

    public async Task<EvaluationSummaryResponse> RunBenchmarkAsync(
        EvaluationRequest? request = null,
        string? knowledgeDir = null,
        CancellationToken cancellationToken = default)
    {
        request ??= new EvaluationRequest();
        var dir = ResolveKnowledgeDir(knowledgeDir);
        var dataset = LoadGoldenDataset(dir);
        var policies = LoadSamplePolicies(dir);

        var strategies = request.Strategies is { Count: > 0 }
            ? request.Strategies.Where(s => !string.IsNullOrWhiteSpace(s)).Select(NormalizeStrategy).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : DefaultStrategies.ToList();

        var topK = Math.Clamp(request.TopK, 3, 10);
        var rerankModes = request.CompareReranking ? new[] { false, true } : new[] { true };

        var response = new EvaluationSummaryResponse
        {
            ExecutedAt = DateTime.UtcNow,
            EmbeddingModel = embeddingClient.ModelName,
            DatasetSize = dataset.Count
        };

        foreach (var strategy in strategies)
        {
            var tempDbPath = Path.Combine(Path.GetTempPath(), $"smartstay_eval_{Guid.NewGuid():N}.db");
            try
            {
                var store = new RagVectorStore($"Data Source={tempDbPath};Pooling=False");
                var totalChunks = await IndexPoliciesAsync(store, policies, strategy, cancellationToken);
                var retriever = new HybridRetriever(store, embeddingClient);

                foreach (var useReranking in rerankModes)
                {
                    var report = await EvaluateSingleRunAsync(
                        dataset,
                        retriever,
                        strategy,
                        useReranking,
                        topK,
                        totalChunks,
                        request.UseRealLlm,
                        request.IncludePerQuestionDetails,
                        cancellationToken);
                    response.Runs.Add(report);
                }
            }
            finally
            {
                TryDeleteTempDb(tempDbPath);
            }
        }

        return response;
    }

    private async Task<int> IndexPoliciesAsync(
        RagVectorStore store,
        IReadOnlyList<(string Key, long LandlordId, string Title, string FileName, string Content)> policies,
        string strategy,
        CancellationToken cancellationToken)
    {
        var totalChunks = 0;
        var opts = ragOptions.Value;

        foreach (var policy in policies)
        {
            List<ChunkDraft> drafts;
            if (string.Equals(strategy, ChunkStrategies.Agentic, StringComparison.OrdinalIgnoreCase))
            {
                var (chunks, _) = await agenticChunker.ChunkAsync(
                    policy.Content, opts.ChunkMaxTokens, opts.ChunkOverlapRatio, cancellationToken);
                drafts = chunks;
            }
            else
            {
                drafts = textChunker.Chunk(policy.Content, strategy, opts.ChunkMaxTokens, opts.ChunkOverlapRatio);
            }

            var embeddings = await embeddingClient.EmbedBatchAsync(
                drafts.Select(d => d.BuildEmbeddingText()).ToList(), cancellationToken);

            var payload = drafts.Select((d, idx) =>
                (d, idx < embeddings.Count ? embeddings[idx] : null, embeddingClient.ModelName)).ToList();

            store.SaveDocumentWithChunks(
                policy.LandlordId, policy.Title, "NOI_QUY", policy.FileName, strategy, policy.Content, payload);

            totalChunks += drafts.Count;
        }

        return totalChunks;
    }

    private async Task<ExperimentRunReport> EvaluateSingleRunAsync(
        IReadOnlyList<GoldenQuestionItem> dataset,
        HybridRetriever retriever,
        string strategy,
        bool useReranking,
        int topK,
        int totalChunks,
        bool useRealLlm,
        bool includeDetails,
        CancellationToken cancellationToken)
    {
        var landlordMap = SamplePolicies.ToDictionary(p => p.Key, p => p.LandlordId, StringComparer.OrdinalIgnoreCase);

        double recall3Sum = 0, recall5Sum = 0, precision3Sum = 0, mrrSum = 0, ndcg5Sum = 0;
        double correctnessSum = 0, faithfulnessSum = 0, relevanceSum = 0, refusalCorrectSum = 0;
        long totalLatencyMs = 0;
        int answerableCount = 0, refusalCount = 0;

        var details = new List<QuestionEvaluationDetail>();

        foreach (var item in dataset)
        {
            var sw = Stopwatch.StartNew();
            var route = queryRouter.Route(item.Question);
            var landlordId = landlordMap.TryGetValue(item.LandlordKey, out var lid) ? lid : 1;

            IReadOnlyList<RetrievedChunk> ranked = [];
            bool refused;
            string answer;
            bool isGrounded;

            if (route.Intent == QueryIntent.PromptInjection)
            {
                refused = true;
                answer = route.DirectReply ?? string.Empty;
                isGrounded = true;
            }
            else
            {
                var candidates = await retriever.RetrieveAsync(landlordId, route.SearchQuery, limit: 15, cancellationToken);
                ranked = useReranking
                    ? await rerankerService.RerankAsync(route.SearchQuery, candidates, limit: Math.Max(5, topK), threshold: 0.35, cancellationToken)
                    : candidates.Take(Math.Max(5, topK)).ToList();

                // Kiểm tra độ phủ bằng chứng thực tế giống RagAskService (KHÔNG nhìn nhãn item.ShouldRefuse để tránh label leakage)
                var contextTop = ranked.Take(topK).ToList();
                var insufficientEvidence = contextTop.Count == 0 ||
                    (route.Intent == QueryIntent.PolicyQa && !EvidenceCoverage.Covers(route.NormalizedQuery, contextTop));

                if (insufficientEvidence)
                {
                    refused = true;
                    answer = "Nội quy hiện tại chưa đề cập thông tin này. Vui lòng liên hệ chủ trọ.";
                    isGrounded = true;
                }
                else
                {
                    refused = false;
                    string candidateAnswer;
                    if (useRealLlm && llmGenerator is not null)
                    {
                        var ctxText = string.Join("\n\n", contextTop.Select(c => $"[{c.Chunk.HeadingPath}]\n{c.Chunk.Content}"));
                        var llmRes = await llmGenerator.GenerateAsync(
                            "Chỉ trả lời ngắn gọn bằng tiếng Việt dựa trên đúng nội quy được cung cấp, không bịa số liệu.",
                            $"NỘI QUY:\n{ctxText}\n\nCÂU HỎI: {item.Question}",
                            cancellationToken);
                        candidateAnswer = llmRes.Success && !string.IsNullOrWhiteSpace(llmRes.Text)
                            ? llmRes.Text
                            : AnswerVerifier.BuildSafeGroundedSummary(contextTop);
                    }
                    else
                    {
                        candidateAnswer = AnswerVerifier.BuildSafeGroundedSummary(contextTop);
                    }

                    var verified = answerVerifier.Verify(candidateAnswer, item.Question, contextTop);
                    answer = verified.FinalAnswer;
                    isGrounded = verified.IsGrounded;
                }
            }

            sw.Stop();
            totalLatencyMs += sw.ElapsedMilliseconds;

            double rr = 0, correctness = 0;
            bool hit3 = false, hit5 = false;

            if (item.ShouldRefuse)
            {
                refusalCount++;
                if (refused)
                {
                    refusalCorrectSum += 1.0;
                    correctness = 1.0;
                }
            }
            else
            {
                answerableCount++;
                var relFlags = ranked.Take(5).Select(r => IsChunkRelevant(r.Chunk, item)).ToList();

                var r3 = ComputeRecallAtK(relFlags, 3);
                var r5 = ComputeRecallAtK(relFlags, 5);
                var p3 = ComputePrecisionAtK(relFlags, 3);
                rr = ComputeMrr(relFlags);
                var ndcg5 = ComputeNdcgAtK(relFlags, 5);

                hit3 = r3 > 0;
                hit5 = r5 > 0;
                recall3Sum += r3;
                recall5Sum += r5;
                precision3Sum += p3;
                mrrSum += rr;
                ndcg5Sum += ndcg5;

                correctness = refused ? 0.0 : ComputeKeywordHitRatio(answer, item.ExpectedKeywords);
                relevanceSum += refused ? 0.0 : ComputeKeywordHitRatio(answer + " " + string.Join(' ', ranked.Take(topK).Select(c => c.Chunk.HeadingPath)), item.ExpectedKeywords);
            }

            correctnessSum += correctness;
            if (isGrounded) faithfulnessSum += 1.0;

            if (includeDetails)
            {
                details.Add(new QuestionEvaluationDetail
                {
                    Id = item.Id,
                    LandlordKey = item.LandlordKey,
                    Category = item.Category,
                    ShouldRefuse = item.ShouldRefuse,
                    Refused = refused,
                    HitAt3 = hit3,
                    HitAt5 = hit5,
                    ReciprocalRank = Math.Round(rr, 4),
                    IsGrounded = isGrounded,
                    CorrectnessScore = Math.Round(correctness, 4),
                    LatencyMs = sw.ElapsedMilliseconds
                });
            }
        }

        var total = Math.Max(1, dataset.Count);
        var ansDiv = Math.Max(1, answerableCount);
        var refDiv = Math.Max(1, refusalCount);

        return new ExperimentRunReport
        {
            Strategy = strategy,
            UseReranking = useReranking,
            TotalQuestions = dataset.Count,
            AnswerableQuestions = answerableCount,
            RefusalQuestions = refusalCount,
            AvgLatencyMs = Math.Round((double)totalLatencyMs / total, 2),
            ChunkCount = totalChunks,
            Retrieval = new RetrievalMetrics
            {
                RecallAt3 = Math.Round(recall3Sum / ansDiv, 4),
                RecallAt5 = Math.Round(recall5Sum / ansDiv, 4),
                PrecisionAt3 = Math.Round(precision3Sum / ansDiv, 4),
                Mrr = Math.Round(mrrSum / ansDiv, 4),
                NdcgAt5 = Math.Round(ndcg5Sum / ansDiv, 4)
            },
            Generation = new GenerationMetrics
            {
                Correctness = Math.Round(correctnessSum / total, 4),
                Faithfulness = Math.Round(faithfulnessSum / total, 4),
                Relevance = Math.Round(relevanceSum / ansDiv, 4),
                RefusalRate = Math.Round(refusalCorrectSum / refDiv, 4)
            },
            Details = details
        };
    }

    public static bool IsChunkRelevant(KnowledgeChunkRecord chunk, GoldenQuestionItem item)
    {
        if (item.ShouldRefuse)
            return false;

        var combined = $"{chunk.HeadingPath}\n{chunk.Content}\n{chunk.ParentContent}";
        if (!string.IsNullOrWhiteSpace(item.ExpectedHeading) &&
            chunk.HeadingPath.Contains(item.ExpectedHeading, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (item.ExpectedKeywords.Count == 0)
            return false;

        var hits = item.ExpectedKeywords.Count(kw =>
            !string.IsNullOrWhiteSpace(kw) &&
            combined.Contains(kw, StringComparison.OrdinalIgnoreCase));

        return hits >= Math.Max(1, (int)Math.Ceiling(item.ExpectedKeywords.Count * 0.5));
    }

    public static double ComputeRecallAtK(IReadOnlyList<bool> relevanceFlags, int k)
    {
        var window = relevanceFlags.Take(k);
        return window.Any(x => x) ? 1.0 : 0.0;
    }

    public static double ComputePrecisionAtK(IReadOnlyList<bool> relevanceFlags, int k)
    {
        if (k <= 0) return 0.0;
        var hits = relevanceFlags.Take(k).Count(x => x);
        return (double)hits / k;
    }

    public static double ComputeMrr(IReadOnlyList<bool> relevanceFlags)
    {
        for (var i = 0; i < relevanceFlags.Count; i++)
        {
            if (relevanceFlags[i])
                return 1.0 / (i + 1);
        }
        return 0.0;
    }

    public static double ComputeNdcgAtK(IReadOnlyList<bool> relevanceFlags, int k)
    {
        var window = relevanceFlags.Take(k).ToList();
        if (window.Count == 0 || !window.Any(x => x))
            return 0.0;

        double dcg = 0;
        for (var i = 0; i < window.Count; i++)
        {
            if (window[i])
                dcg += 1.0 / Math.Log2(i + 2);
        }

        var idealHits = window.Count(x => x);
        double idcg = 0;
        for (var i = 0; i < idealHits; i++)
            idcg += 1.0 / Math.Log2(i + 2);

        return idcg <= 0 ? 0.0 : dcg / idcg;
    }

    private static double ComputeKeywordHitRatio(string text, IReadOnlyList<string> keywords)
    {
        if (keywords.Count == 0)
            return 1.0;

        var hits = keywords.Count(kw =>
            !string.IsNullOrWhiteSpace(kw) &&
            text.Contains(kw, StringComparison.OrdinalIgnoreCase));
        return (double)hits / keywords.Count;
    }

    private static List<(string Key, long LandlordId, string Title, string FileName, string Content)> LoadSamplePolicies(string dir)
    {
        var list = new List<(string, long, string, string, string)>();
        foreach (var (key, landlordId, title, fileName) in SamplePolicies)
        {
            var path = Path.Combine(dir, fileName);
            if (!File.Exists(path))
                throw new FileNotFoundException($"Thiếu file nội quy mẫu {fileName}.", path);

            list.Add((key, landlordId, title, fileName, DocumentExtractor.NormalizeText(File.ReadAllText(path))));
        }
        return list;
    }

    private static string NormalizeStrategy(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "fixedsize" => ChunkStrategies.FixedSize,
        "recursive" => ChunkStrategies.Recursive,
        "agentic" => ChunkStrategies.Agentic,
        _ => ChunkStrategies.StructureAware
    };

    private void TryDeleteTempDb(string path)
    {
        try
        {
            SqliteConnection.ClearAllPools();
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var target = path + suffix;
                if (File.Exists(target))
                    File.Delete(target);
            }
        }
        catch (IOException ex)
        {
            logger.LogDebug(ex, "Could not delete temporary eval DB {Path}", path);
        }
    }
}
