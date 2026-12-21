using System.Text;
using System.Text.RegularExpressions;

namespace RentalManagement.MobileApi.Rag.Services;

public sealed record VerificationResult(
    bool IsGrounded,
    string FinalAnswer,
    List<string> UngroundedNumbers);

/// <summary>
/// Chống bịa số liệu (hallucination): kiểm tra mọi con số trong câu trả lời của LLM
/// phải tồn tại trong tài liệu trích xuất (Content/ParentContent) HOẶC trong chính câu hỏi của khách
/// (ví dụ: "ở 5 ngày thêm 3 người"). Tự bỏ qua số thứ tự đầu dòng dạng "1.", "2.".
/// </summary>
public class AnswerVerifier
{
    private static readonly Regex BulletPrefixRegex = new(
        @"(?m)^\s*\d{1,2}\.\s+",
        RegexOptions.Compiled);

    private static readonly Regex NumberTokenRegex = new(
        @"\d+(?:[.,:]\d+)*(?:[hH]\d{0,2})?",
        RegexOptions.Compiled);

    private static readonly Regex SeparatorRegex = new(
        @"[.,]",
        RegexOptions.Compiled);

    public VerificationResult Verify(
        string answer,
        string question,
        IReadOnlyList<RetrievedChunk> chunks)
    {
        if (string.IsNullOrWhiteSpace(answer))
            return new VerificationResult(false, BuildSafeGroundedSummary(chunks), []);

        var allowedTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        CollectNormalizedNumbers(question, allowedTokens);
        foreach (var item in chunks)
        {
            CollectNormalizedNumbers(item.Chunk.Content, allowedTokens);
            CollectNormalizedNumbers(item.Chunk.ParentContent, allowedTokens);
            CollectNormalizedNumbers(item.Chunk.HeadingPath, allowedTokens);
        }

        var cleanedAnswer = BulletPrefixRegex.Replace(answer, string.Empty);
        var ungrounded = new List<string>();

        foreach (Match match in NumberTokenRegex.Matches(cleanedAnswer))
        {
            var rawToken = match.Value.Trim();
            if (string.IsNullOrEmpty(rawToken))
                continue;

            var keys = ExpandNumberKeys(rawToken);
            if (!keys.Any(allowedTokens.Contains) && !ungrounded.Contains(rawToken, StringComparer.OrdinalIgnoreCase))
            {
                ungrounded.Add(rawToken);
            }
        }

        if (ungrounded.Count == 0)
            return new VerificationResult(true, answer.Trim(), []);

        return new VerificationResult(false, BuildSafeGroundedSummary(chunks), ungrounded);
    }

    private static void CollectNormalizedNumbers(string? text, HashSet<string> target)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        foreach (Match match in NumberTokenRegex.Matches(text))
        {
            foreach (var key in ExpandNumberKeys(match.Value))
                target.Add(key);
        }
    }

    private static IEnumerable<string> ExpandNumberKeys(string token)
    {
        var lower = token.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(lower))
            yield break;

        yield return lower;

        // Chuẩn hóa giờ: 23h00 / 23:00 / 23h -> 23:00, 23, 00
        if (lower.Contains('h') || lower.Contains(':'))
        {
            var parts = lower.Split(['h', ':'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 1)
                yield return parts[0];
            if (parts.Length == 2)
                yield return $"{parts[0]}:{parts[1]}";
            else if (parts.Length == 1)
                yield return $"{parts[0]}:00";
            yield break;
        }

        // Chuẩn hóa giá tiền: 3.500 / 3,500 -> 3500
        var stripped = SeparatorRegex.Replace(lower, string.Empty);
        if (!string.IsNullOrEmpty(stripped) && stripped != lower)
            yield return stripped;
    }

    public static string BuildSafeGroundedSummary(IReadOnlyList<RetrievedChunk> chunks)
    {
        if (chunks.Count == 0)
            return "Hiện chưa tìm thấy thông tin phù hợp trong nội quy của khu trọ. Vui lòng liên hệ chủ trọ để được xác nhận.";

        var sb = new StringBuilder();
        sb.AppendLine("Theo tài liệu nội quy hiện hành của khu trọ:");
        foreach (var item in chunks.Take(2))
        {
            var heading = string.IsNullOrWhiteSpace(item.Chunk.HeadingPath)
                ? item.Chunk.DocumentTitle
                : item.Chunk.HeadingPath;
            var excerpt = item.Chunk.Content.Trim();
            if (excerpt.Length > 320)
                excerpt = excerpt[..320].TrimEnd() + "...";
            sb.AppendLine($"• {heading}: {excerpt}");
        }
        return sb.ToString().Trim();
    }
}
