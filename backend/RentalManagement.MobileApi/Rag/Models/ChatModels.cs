using System.ComponentModel.DataAnnotations;

namespace RentalManagement.MobileApi.Rag.Models;

public class NvidiaOptions
{
    public const string SectionName = "Nvidia";

    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "nvidia/nemotron-3.5-lightning-30b-a3b";
    public string BaseUrl { get; set; } = "https://integrate.api.nvidia.com/v1/";
    public bool EnableThinking { get; set; }
    public int ReasoningBudget { get; set; } = 512;
    public int MaxOutputTokens { get; set; } = 1024;
    public int TimeoutSeconds { get; set; } = 25;
}

public class GeminiOptions
{
    public const string SectionName = "Gemini";

    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gemini-2.5-flash-lite";
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com";
    public int TimeoutSeconds { get; set; } = 25;
}

public class LlmOptions
{
    public const string SectionName = "Llm";

    /// <summary>Auto (NVIDIA -> Gemini -> Ollama), Nvidia, Gemini, hoặc Ollama.</summary>
    public string Provider { get; set; } = "Auto";
}

public class AskQuestionRequest
{
    [Required(ErrorMessage = "Vui lòng nhập câu hỏi.")]
    [MaxLength(1000)]
    public string Question { get; set; } = string.Empty;

    /// <summary>Câu hỏi trước đó (tùy chọn) để giữ ngữ cảnh khi khách hỏi nối tiếp ngắn.</summary>
    [MaxLength(500)]
    public string? PreviousQuestion { get; set; }
}

public class RagCitationDto
{
    public long DocumentId { get; set; }
    public string DocumentTitle { get; set; } = string.Empty;
    public int Version { get; set; }
    public string HeadingPath { get; set; } = string.Empty;
    public string Excerpt { get; set; } = string.Empty;
    public double Score { get; set; }
}

public class AskQuestionResponse
{
    public string Answer { get; set; } = string.Empty;
    public string Intent { get; set; } = "PolicyQa";
    public bool IsGrounded { get; set; } = true;
    public bool CacheHit { get; set; }
    public long LatencyMs { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string PolicyVersion { get; set; } = "v0";
    public List<RagCitationDto> Citations { get; set; } = [];
    public List<string> SuggestedFollowUps { get; set; } = [];
}

public class ChatHistoryItemDto
{
    public long Id { get; set; }
    public string Question { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public long LatencyMs { get; set; }
    public bool CacheHit { get; set; }
    public List<RagCitationDto> Citations { get; set; } = [];
    public DateTime CreatedAt { get; set; }
}

public enum QueryIntent
{
    PolicyQa,
    Greeting,
    SmallTalk,
    PersonalRoomInfo,
    PromptInjection,
    BroadQuery
}

public sealed record QueryRouteResult(
    QueryIntent Intent,
    string NormalizedQuery,
    string SearchQuery,
    string? DirectReply,
    List<string> SuggestedFollowUps,
    bool UsedFollowUpContext);

public sealed record LlmGenerateResult(
    bool Success,
    string Text,
    string Provider,
    string? Error = null);
