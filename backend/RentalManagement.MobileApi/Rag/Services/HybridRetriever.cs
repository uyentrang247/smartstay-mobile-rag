using RentalManagement.MobileApi.Rag.Data;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

public sealed record RetrievedChunk(KnowledgeChunkRecord Chunk, double Score);

public class HybridRetriever(RagVectorStore store, IEmbeddingClient embeddingClient,
    RedisRagCacheService? redisCache = null)
{
    public async Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(long landlordId, string query, int limit = 15, CancellationToken cancellationToken = default)
    {
        if (landlordId <= 0 || string.IsNullOrWhiteSpace(query)) return [];
        var sparse = store.SearchFts(landlordId, query, 100).Select(x => x.Chunk).ToList();
        var embeddingKey = redisCache is null ? null : RedisRagCacheService.Key(
            "emb", landlordId, store.GetActivePolicyVersion(landlordId), $"{embeddingClient.ModelName}\n{query}");
        var vector = embeddingKey is null ? null : await redisCache!.GetAsync<float[]>(embeddingKey, cancellationToken);
        if (vector is null)
        {
            vector = await embeddingClient.EmbedAsync(query, cancellationToken);
            if (embeddingKey is not null && vector is { Length: > 0 })
                await redisCache!.SetAsync(embeddingKey, vector, cancellationToken);
        }
        var dense = vector is null ? [] : store.GetActiveEmbeddedChunks(landlordId, embeddingClient.ModelName)
            .Where(x => x.Embedding?.Length == vector.Length)
            .Select(x => new { Chunk = x, Score = Cosine(vector, x.Embedding!) })
            .OrderByDescending(x => x.Score).Take(100).Select(x => x.Chunk).ToList();

        var scores = new Dictionary<long, RetrievedChunk>();
        AddRanks(sparse, scores);
        AddRanks(dense, scores);
        return scores.Values.OrderByDescending(x => x.Score).ThenBy(x => x.Chunk.Id).Take(Math.Clamp(limit, 1, 100)).ToList();
    }

    private static void AddRanks(IReadOnlyList<KnowledgeChunkRecord> ranked, Dictionary<long, RetrievedChunk> scores)
    {
        for (var i = 0; i < ranked.Count; i++)
        {
            var chunk = ranked[i];
            var score = 1.0 / (60 + i + 1);
            scores[chunk.Id] = scores.TryGetValue(chunk.Id, out var old)
                ? old with { Score = old.Score + score }
                : new RetrievedChunk(chunk, score);
        }
    }

    private static double Cosine(float[] a, float[] b)
    {
        double dot = 0, aa = 0, bb = 0;
        for (var i = 0; i < a.Length; i++) { dot += a[i] * b[i]; aa += a[i] * a[i]; bb += b[i] * b[i]; }
        return aa == 0 || bb == 0 ? 0 : dot / Math.Sqrt(aa * bb);
    }
}
