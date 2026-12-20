using System.Text;
using System.Text.RegularExpressions;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Cắt đoạn tài liệu nội quy theo 3 chiến lược chuẩn để so sánh thực nghiệm:
/// FixedSize, Recursive và StructureAware (mặc định 320 token / 15% overlap + Parent-Child).
/// </summary>
public class TextChunker
{
    private static readonly Regex MarkdownHeadingRegex = new(@"^(#{1,3})\s+(.+)$", RegexOptions.Compiled);
    private static readonly Regex ClauseHeadingRegex = new(
        @"^(?:(?:CHƯƠNG|Chương|PHẦN|Phần)\s+[IVXLCDM\d]+|(?:ĐIỀU|Điều|MỤC|Mục)\s+\d+|[IVXLCDM]+\.\s+\S+|\d+\.\s+[\p{Lu}])(.*)$",
        RegexOptions.Compiled);
    private static readonly Regex SentenceSplitRegex = new(@"(?<=[\.\!\?;\n])\s+", RegexOptions.Compiled);

    public List<ChunkDraft> Chunk(
        string text,
        string? strategy = null,
        int maxTokens = 320,
        double overlapRatio = 0.15)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        maxTokens = Math.Clamp(maxTokens, 64, 2000);
        overlapRatio = Math.Clamp(overlapRatio, 0.0, 0.4);
        var normalizedStrategy = string.IsNullOrWhiteSpace(strategy) ? ChunkStrategies.StructureAware : strategy.Trim();

        return normalizedStrategy.ToLowerInvariant() switch
        {
            "fixedsize" => ChunkFixedSize(text, maxTokens, overlapRatio),
            "recursive" => ChunkRecursive(text, maxTokens, overlapRatio),
            _ => ChunkStructureAware(text, maxTokens, overlapRatio)
        };
    }

    public static int EstimateTokens(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return 0;
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        return Math.Max(1, (int)Math.Ceiling(words * 1.3));
    }

    private static List<ChunkDraft> ChunkFixedSize(string text, int maxTokens, double overlapRatio)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var maxWords = Math.Max(20, (int)(maxTokens / 1.3));
        var overlapWords = Math.Clamp((int)(maxWords * overlapRatio), 0, maxWords - 1);
        var step = Math.Max(1, maxWords - overlapWords);

        var drafts = new List<ChunkDraft>();
        for (var i = 0; i < words.Length; i += step)
        {
            var count = Math.Min(maxWords, words.Length - i);
            var content = string.Join(' ', words, i, count).Trim();
            if (string.IsNullOrWhiteSpace(content))
                continue;

            drafts.Add(new ChunkDraft
            {
                ChunkIndex = drafts.Count,
                HeadingPath = string.Empty,
                Content = content,
                ParentContent = content,
                TokenEstimate = EstimateTokens(content)
            });

            if (i + count >= words.Length)
                break;
        }
        return drafts;
    }

    private static List<ChunkDraft> ChunkRecursive(string text, int maxTokens, double overlapRatio)
    {
        var paragraphs = text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var drafts = new List<ChunkDraft>();
        var current = new List<string>();
        var currentTokens = 0;

        foreach (var para in paragraphs)
        {
            var paraTokens = EstimateTokens(para);
            if (paraTokens > maxTokens)
            {
                FlushBuffer(drafts, current, string.Empty, string.Empty, overlapRatio);
                currentTokens = 0;

                foreach (var sub in SplitBySentences(para, maxTokens, overlapRatio))
                {
                    drafts.Add(new ChunkDraft
                    {
                        ChunkIndex = drafts.Count,
                        HeadingPath = string.Empty,
                        Content = sub,
                        ParentContent = para,
                        TokenEstimate = EstimateTokens(sub)
                    });
                }
                continue;
            }

            if (currentTokens + paraTokens > maxTokens && current.Count > 0)
            {
                FlushBuffer(drafts, current, string.Empty, string.Empty, overlapRatio);
                currentTokens = EstimateTokens(string.Join("\n\n", current));
            }

            current.Add(para);
            currentTokens += paraTokens;
        }

        if (current.Count > 0)
        {
            var content = string.Join("\n\n", current).Trim();
            drafts.Add(new ChunkDraft
            {
                ChunkIndex = drafts.Count,
                HeadingPath = string.Empty,
                Content = content,
                ParentContent = content,
                TokenEstimate = EstimateTokens(content)
            });
        }

        return drafts;
    }

    /// <summary>
    /// Structure-Aware + Parent-Child Chunking:
    /// Gom nội dung theo Heading / Điều khoản (Parent), sau đó cắt Child <= maxTokens có 15% overlap
    /// nhưng vẫn đính kèm ParentContent để LLM đủ ngữ cảnh khi sinh câu trả lời.
    /// </summary>
    private static List<ChunkDraft> ChunkStructureAware(string text, int maxTokens, double overlapRatio)
    {
        var sections = ParseSections(text);
        var drafts = new List<ChunkDraft>();

        foreach (var (headingPath, sectionBody) in sections)
        {
            if (string.IsNullOrWhiteSpace(sectionBody))
                continue;

            var parentContent = string.IsNullOrWhiteSpace(headingPath)
                ? sectionBody.Trim()
                : $"{headingPath}\n{sectionBody.Trim()}";

            if (EstimateTokens(sectionBody) <= maxTokens)
            {
                drafts.Add(new ChunkDraft
                {
                    ChunkIndex = drafts.Count,
                    HeadingPath = headingPath,
                    Content = sectionBody.Trim(),
                    ParentContent = parentContent,
                    TokenEstimate = EstimateTokens(sectionBody)
                });
                continue;
            }

            var paragraphs = sectionBody.Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var buffer = new List<string>();
            var bufferTokens = 0;

            foreach (var para in paragraphs)
            {
                var paraTokens = EstimateTokens(para);
                if (paraTokens > maxTokens)
                {
                    FlushBuffer(drafts, buffer, headingPath, parentContent, overlapRatio);
                    bufferTokens = 0;

                    foreach (var sub in SplitBySentences(para, maxTokens, overlapRatio))
                    {
                        drafts.Add(new ChunkDraft
                        {
                            ChunkIndex = drafts.Count,
                            HeadingPath = headingPath,
                            Content = sub,
                            ParentContent = parentContent,
                            TokenEstimate = EstimateTokens(sub)
                        });
                    }
                    continue;
                }

                if (bufferTokens + paraTokens > maxTokens && buffer.Count > 0)
                {
                    FlushBuffer(drafts, buffer, headingPath, parentContent, overlapRatio);
                    bufferTokens = EstimateTokens(string.Join("\n\n", buffer));
                }

                buffer.Add(para);
                bufferTokens += paraTokens;
            }

            if (buffer.Count > 0)
            {
                var content = string.Join("\n\n", buffer).Trim();
                drafts.Add(new ChunkDraft
                {
                    ChunkIndex = drafts.Count,
                    HeadingPath = headingPath,
                    Content = content,
                    ParentContent = parentContent,
                    TokenEstimate = EstimateTokens(content)
                });
            }
        }

        return drafts;
    }

    private static List<(string HeadingPath, string Body)> ParseSections(string text)
    {
        var sections = new List<(string HeadingPath, string Body)>();
        var headingStack = new string?[3];
        var currentBody = new StringBuilder();

        void CommitSection()
        {
            var body = currentBody.ToString().Trim();
            if (string.IsNullOrWhiteSpace(body))
                return;

            var path = string.Join(" > ", headingStack.Where(h => !string.IsNullOrWhiteSpace(h)));
            sections.Add((path, body));
            currentBody.Clear();
        }

        var lines = text.Replace("\r\n", "\n").Split('\n');
        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line))
            {
                if (currentBody.Length > 0 && !currentBody.ToString().EndsWith("\n\n", StringComparison.Ordinal))
                    currentBody.Append("\n\n");
                continue;
            }

            var mdMatch = MarkdownHeadingRegex.Match(line);
            if (mdMatch.Success)
            {
                CommitSection();
                var level = Math.Clamp(mdMatch.Groups[1].Value.Length, 1, 3) - 1;
                headingStack[level] = mdMatch.Groups[2].Value.Trim();
                for (var i = level + 1; i < headingStack.Length; i++)
                    headingStack[i] = null;
                continue;
            }

            if (line.Length <= 120 && ClauseHeadingRegex.IsMatch(line))
            {
                CommitSection();
                headingStack[1] = line;
                headingStack[2] = null;
                continue;
            }

            if (currentBody.Length > 0 && !currentBody.ToString().EndsWith('\n'))
                currentBody.Append('\n');
            currentBody.Append(line);
        }

        CommitSection();
        return sections;
    }

    private static void FlushBuffer(
        List<ChunkDraft> drafts,
        List<string> buffer,
        string headingPath,
        string parentContent,
        double overlapRatio)
    {
        if (buffer.Count == 0)
            return;

        var content = string.Join("\n\n", buffer).Trim();
        drafts.Add(new ChunkDraft
        {
            ChunkIndex = drafts.Count,
            HeadingPath = headingPath,
            Content = content,
            ParentContent = string.IsNullOrWhiteSpace(parentContent) ? content : parentContent,
            TokenEstimate = EstimateTokens(content)
        });

        var overlapTail = BuildOverlapTail(content, overlapRatio);
        buffer.Clear();
        if (!string.IsNullOrWhiteSpace(overlapTail))
            buffer.Add(overlapTail);
    }

    private static List<string> SplitBySentences(string paragraph, int maxTokens, double overlapRatio)
    {
        var sentences = SentenceSplitRegex.Split(paragraph)
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();

        if (sentences.Count <= 1)
            return ChunkFixedSize(paragraph, maxTokens, overlapRatio).Select(c => c.Content).ToList();

        var chunks = new List<string>();
        var current = new List<string>();
        var currentTokens = 0;

        foreach (var sentence in sentences)
        {
            var tokens = EstimateTokens(sentence);
            if (currentTokens + tokens > maxTokens && current.Count > 0)
            {
                var built = string.Join(' ', current).Trim();
                chunks.Add(built);
                var tail = BuildOverlapTail(built, overlapRatio);
                current.Clear();
                if (!string.IsNullOrWhiteSpace(tail))
                    current.Add(tail);
                currentTokens = EstimateTokens(tail);
            }

            current.Add(sentence);
            currentTokens += tokens;
        }

        if (current.Count > 0)
            chunks.Add(string.Join(' ', current).Trim());

        return chunks;
    }

    private static string BuildOverlapTail(string text, double overlapRatio)
    {
        if (overlapRatio <= 0 || string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var keep = Math.Clamp((int)Math.Ceiling(words.Length * overlapRatio), 0, Math.Min(60, words.Length / 2));
        return keep <= 0 ? string.Empty : string.Join(' ', words[^keep..]);
    }
}
