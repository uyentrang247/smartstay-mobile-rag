using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Cổng kiểm tra độ phủ bằng chứng từ vựng (conservative lexical gate, học từ SOA):
/// Chặn LLM tự suy diễn ưu đãi, ngoại lệ hoặc đối tượng cụ thể không hề được nhắc trong nội quy.
/// </summary>
public static class EvidenceCoverage
{
    private static readonly HashSet<string> StopWords = new(
        "co duoc khong nha tro phong toi minh ban la thi va hay hoac cho phep hoi the nao bao nhieu tien gia phi mot moi dung roi a nhe vay trong tai cua khi neu voi cac nhung nay do ve can muon phai lam sao xin tren theo se da the that con may voi lai dem ngu muon mien phi khu"
            .Split(' '),
        StringComparer.Ordinal);

    private static readonly (Regex Pattern, string Replacement)[] Aliases =
    [
        (new Regex(@"\b(wi fi|wifi)\b", RegexOptions.Compiled), "wifi"),
        (new Regex(@"\b(dong cua)\b", RegexOptions.Compiled), "dong cong"),
        (new Regex(@"\b(giam gia|giam phi|chiet khau|uu dai)\b", RegexOptions.Compiled), "giamphi"),
        (new Regex(@"\b(son lai|son tuong|doi mau tuong|son phong)\b", RegexOptions.Compiled), "sontuong"),
        (new Regex(@"\b(lau nam|lau dai|dai han)\b", RegexOptions.Compiled), "launam"),
        (new Regex(@"\b(ho boi|be boi)\b", RegexOptions.Compiled), "hoboi"),
        (new Regex(@"\b(o to|oto|xe hoi)\b", RegexOptions.Compiled), "oto"),
        (new Regex(@"\b(xe dap dien|thue xe)\b", RegexOptions.Compiled), "xedapdien")
    ];

    private static readonly HashSet<string> MustBeExplicitTerms = new(
        ["giamphi", "sontuong", "launam", "tho", "hamster", "chim", "ran", "khoan", "dieuhoa", "maylanh", "hoboi", "oto", "xedapdien"],
        StringComparer.Ordinal);

    private static readonly Regex WordRegex = new(@"[a-z0-9]+", RegexOptions.Compiled);

    public static bool HasUnsatisfiedExplicitTerm(string question, IReadOnlyList<RetrievedChunk> chunks)
    {
        if (string.IsNullOrWhiteSpace(question))
            return false;

        var normalizedQuestion = Normalize(question);
        var terms = WordRegex.Matches(normalizedQuestion)
            .Select(m => m.Value)
            .Where(t => t.Length > 1 && !StopWords.Contains(t))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (terms.Length == 0)
            return false;

        var evidenceText = string.Join(" ", chunks.Select(c => $"{c.Chunk.HeadingPath} {c.Chunk.Content} {c.Chunk.ParentContent}"));
        var evidence = " " + Regex.Replace(Normalize(evidenceText), @"[^a-z0-9]+", " ") + " ";

        return terms.Any(term =>
            MustBeExplicitTerms.Contains(term) &&
            !evidence.Contains(" " + term + " ", StringComparison.Ordinal));
    }

    public static bool Covers(string question, IReadOnlyList<RetrievedChunk> chunks)
    {
        if (string.IsNullOrWhiteSpace(question) || chunks.Count == 0)
            return false;

        if (HasUnsatisfiedExplicitTerm(question, chunks))
            return false;

        var normalizedQuestion = Normalize(question);
        var terms = WordRegex.Matches(normalizedQuestion)
            .Select(m => m.Value)
            .Where(t => t.Length > 1 && !StopWords.Contains(t))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (terms.Length == 0)
            return true;

        var evidenceText = string.Join(" ", chunks.Select(c => $"{c.Chunk.HeadingPath} {c.Chunk.Content} {c.Chunk.ParentContent}"));
        var evidence = " " + Regex.Replace(Normalize(evidenceText), @"[^a-z0-9]+", " ") + " ";

        // Nếu câu hỏi và đoạn bằng chứng khớp cùng chủ đề chuẩn (sau khi quy đổi từ đồng nghĩa) -> chấp nhận.
        var canonicalTokens = VietnameseSynonyms.Groups.Select(g => g.CanonicalToken).ToHashSet(StringComparer.Ordinal);
        if (terms.Any(t => canonicalTokens.Contains(t) && evidence.Contains(" " + t + " ", StringComparison.Ordinal)))
            return true;

        // Nếu Reranker đánh giá mức liên quan cao (>= 0.70) và không vi phạm từ cấm ngoài phạm vi -> chấp nhận câu dài đời thường.
        if (chunks.Max(c => c.Score) >= 0.70)
            return true;

        var matched = terms.Count(t => evidence.Contains(" " + t + " ", StringComparison.Ordinal));
        return matched >= Math.Ceiling(terms.Length * 0.55);
    }

    public static string RemoveDiacritics(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var normalized = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }
        return sb.ToString()
            .Normalize(NormalizationForm.FormC)
            .Replace('đ', 'd')
            .Replace('Đ', 'D')
            .ToLowerInvariant();
    }

    private static string Normalize(string text)
    {
        var result = RemoveDiacritics(QueryRouter.NormalizeVietnamese(text));
        result = VietnameseSynonyms.CanonicalizeForCoverage(result);
        foreach (var (pattern, replacement) in Aliases)
            result = pattern.Replace(result, replacement);
        return result;
    }
}
