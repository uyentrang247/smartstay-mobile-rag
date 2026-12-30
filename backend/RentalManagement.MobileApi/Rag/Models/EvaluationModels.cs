namespace RentalManagement.MobileApi.Rag.Models;

public class GoldenQuestionItem
{
    public string Id { get; set; } = string.Empty;
    public string LandlordKey { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Question { get; set; } = string.Empty;
    public string ExpectedHeading { get; set; } = string.Empty;
    public List<string> ExpectedKeywords { get; set; } = [];
    public bool ShouldRefuse { get; set; }
}

public class GoldenDatasetSummary
{
    public int TotalQuestions { get; set; }
    public int AnswerableQuestions { get; set; }
    public int RefusalQuestions { get; set; }
    public Dictionary<string, int> ByCategory { get; set; } = [];
    public Dictionary<string, int> ByLandlord { get; set; } = [];
}

public class EvaluationRequest
{
    /// <summary>Các chiến lược cần so sánh: FixedSize, Recursive, StructureAware, Agentic.</summary>
    public List<string>? Strategies { get; set; }

    /// <summary>Nếu true, chạy đối chứng cả không Reranking và có Reranking trên cùng dữ liệu.</summary>
    public bool CompareReranking { get; set; } = true;

    /// <summary>Số chunk lấy để đánh giá sinh đáp án (mặc định 4, tối đa 10).</summary>
    public int TopK { get; set; } = 4;

    /// <summary>Nếu true, gọi ILlmGenerator thật để sinh câu trả lời thay vì chỉ dùng bản trích xuất an toàn.</summary>
    public bool UseRealLlm { get; set; }

    public bool IncludePerQuestionDetails { get; set; }
}

public class RetrievalMetrics
{
    public double RecallAt3 { get; set; }
    public double RecallAt5 { get; set; }
    public double PrecisionAt3 { get; set; }
    public double Mrr { get; set; }
    public double NdcgAt5 { get; set; }
}

public class GenerationMetrics
{
    public double Correctness { get; set; }
    public double Faithfulness { get; set; }
    public double Relevance { get; set; }
    public double RefusalRate { get; set; }
}

public class QuestionEvaluationDetail
{
    public string Id { get; set; } = string.Empty;
    public string LandlordKey { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public bool ShouldRefuse { get; set; }
    public bool Refused { get; set; }
    public bool HitAt3 { get; set; }
    public bool HitAt5 { get; set; }
    public double ReciprocalRank { get; set; }
    public bool IsGrounded { get; set; }
    public double CorrectnessScore { get; set; }
    public long LatencyMs { get; set; }
}

public class ExperimentRunReport
{
    public string Strategy { get; set; } = string.Empty;
    public bool UseReranking { get; set; }
    public int TotalQuestions { get; set; }
    public int AnswerableQuestions { get; set; }
    public int RefusalQuestions { get; set; }
    public double AvgLatencyMs { get; set; }
    public int ChunkCount { get; set; }
    public RetrievalMetrics Retrieval { get; set; } = new();
    public GenerationMetrics Generation { get; set; } = new();
    public List<QuestionEvaluationDetail> Details { get; set; } = [];
}

public class EvaluationSummaryResponse
{
    public DateTime ExecutedAt { get; set; } = DateTime.UtcNow;
    public string EmbeddingModel { get; set; } = string.Empty;
    public int DatasetSize { get; set; }
    public List<ExperimentRunReport> Runs { get; set; } = [];
}
