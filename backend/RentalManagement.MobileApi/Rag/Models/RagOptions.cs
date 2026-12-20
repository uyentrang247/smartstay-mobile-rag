namespace RentalManagement.MobileApi.Rag.Models;

public class RagOptions
{
    public const string SectionName = "Rag";

    public string ChunkStrategy { get; set; } = "StructureAware";
    public int ChunkMaxTokens { get; set; } = 320;
    public double ChunkOverlapRatio { get; set; } = 0.15;
    public int TopK { get; set; } = 5;
    public int RrfK { get; set; } = 60;
    public bool EnableRedisCache { get; set; } = true;
}

public class OllamaOptions
{
    public const string SectionName = "Ollama";

    public string BaseUrl { get; set; } = "http://127.0.0.1:11434";
    public string Model { get; set; } = "qwen3:1.7b";
    public string EmbeddingModel { get; set; } = "bge-m3";
    public string RerankerModel { get; set; } = "bge-reranker-v2-m3";
    public int TimeoutSeconds { get; set; } = 120;
}
