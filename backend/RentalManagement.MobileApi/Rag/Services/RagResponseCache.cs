using System.Collections.Concurrent;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Bộ nhớ đệm câu trả lời RAG cô lập cứng theo (LandlordId, PolicyVersion, NormalizedQuery).
/// TTL 15 phút, tối đa 500 mục; tự động xóa toàn bộ mục của LandlordId khi chủ trọ thêm/sửa/xóa nội quy.
/// </summary>
public class RagResponseCache
{
    private const int MaxEntries = 500;
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(15);

    private sealed record CacheEntry(long LandlordId, AskQuestionResponse Response, DateTimeOffset ExpiresAt);

    private readonly ConcurrentDictionary<string, CacheEntry> _entries = new(StringComparer.Ordinal);

    public bool TryGet(
        long landlordId,
        string policyVersion,
        string normalizedQuery,
        out AskQuestionResponse? cached)
    {
        cached = null;
        if (landlordId <= 0 || string.IsNullOrWhiteSpace(normalizedQuery))
            return false;

        var key = BuildKey(landlordId, policyVersion, normalizedQuery);
        if (!_entries.TryGetValue(key, out var entry))
            return false;

        if (DateTimeOffset.UtcNow >= entry.ExpiresAt)
        {
            _entries.TryRemove(key, out _);
            return false;
        }

        cached = CloneResponse(entry.Response);
        return true;
    }

    public void Set(
        long landlordId,
        string policyVersion,
        string normalizedQuery,
        AskQuestionResponse response)
    {
        if (landlordId <= 0 || string.IsNullOrWhiteSpace(normalizedQuery))
            return;

        if (_entries.Count >= MaxEntries)
            EvictExpiredOrOldest();

        var key = BuildKey(landlordId, policyVersion, normalizedQuery);
        _entries[key] = new CacheEntry(
            landlordId,
            CloneResponse(response),
            DateTimeOffset.UtcNow.Add(DefaultTtl));
    }

    public int InvalidateLandlord(long landlordId)
    {
        var removed = 0;
        foreach (var pair in _entries)
        {
            if (pair.Value.LandlordId == landlordId && _entries.TryRemove(pair.Key, out _))
                removed++;
        }
        return removed;
    }

    private void EvictExpiredOrOldest()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var pair in _entries)
        {
            if (now >= pair.Value.ExpiresAt)
                _entries.TryRemove(pair.Key, out _);
        }

        if (_entries.Count < MaxEntries)
            return;

        foreach (var key in _entries.OrderBy(p => p.Value.ExpiresAt).Take(MaxEntries / 4).Select(p => p.Key).ToList())
            _entries.TryRemove(key, out _);
    }

    private static string BuildKey(long landlordId, string policyVersion, string normalizedQuery) =>
        $"{landlordId}|{policyVersion}|{normalizedQuery.Trim().ToLowerInvariant()}";

    private static AskQuestionResponse CloneResponse(AskQuestionResponse source) => new()
    {
        Answer = source.Answer,
        Intent = source.Intent,
        IsGrounded = source.IsGrounded,
        CacheHit = source.CacheHit,
        LatencyMs = source.LatencyMs,
        Provider = source.Provider,
        PolicyVersion = source.PolicyVersion,
        Citations = source.Citations.Select(c => new RagCitationDto
        {
            DocumentId = c.DocumentId,
            DocumentTitle = c.DocumentTitle,
            Version = c.Version,
            HeadingPath = c.HeadingPath,
            Excerpt = c.Excerpt,
            Score = c.Score
        }).ToList(),
        SuggestedFollowUps = [.. source.SuggestedFollowUps]
    };
}
