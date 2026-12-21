using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Trích xuất văn bản thuần từ 4 định dạng nội quy được hỗ trợ: .docx, .pdf, .md, .txt.
/// Giữ cấu trúc đoạn văn và tiêu đề Heading để phục vụ Structure-Aware Chunking.
/// </summary>
public class DocumentExtractor
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".docx", ".pdf", ".md", ".txt"
    };

    private static readonly Regex MultiBlankLinesRegex = new(@"\n{3,}", RegexOptions.Compiled);

    public bool IsSupportedExtension(string fileName)
    {
        var ext = Path.GetExtension(fileName ?? string.Empty);
        return SupportedExtensions.Contains(ext);
    }

    public async Task<string> ExtractTextAsync(Stream stream, string fileName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("Tên tệp không được để trống.", nameof(fileName));

        var ext = Path.GetExtension(fileName);
        if (!SupportedExtensions.Contains(ext))
            throw new ArgumentException($"Định dạng '{ext}' không được hỗ trợ. Chỉ chấp nhận .docx, .pdf, .md, .txt.");

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length == 0)
            throw new ArgumentException("Tệp tải lên không có nội dung.");
        if (buffer.Length > MaxFileSizeBytes)
            throw new ArgumentException("Kích thước tệp vượt quá giới hạn 10 MB.");

        buffer.Position = 0;

        var raw = ext.ToLowerInvariant() switch
        {
            ".docx" => ExtractFromDocx(buffer),
            ".pdf" => ExtractFromPdf(buffer),
            ".md" or ".txt" => await ExtractFromPlainTextAsync(buffer, cancellationToken),
            _ => throw new ArgumentException($"Định dạng '{ext}' không được hỗ trợ.")
        };

        var normalized = NormalizeText(raw);
        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException("Không trích xuất được nội dung văn bản từ tệp.");

        return normalized;
    }

    private static string ExtractFromDocx(Stream stream)
    {
        using var wordDoc = WordprocessingDocument.Open(stream, isEditable: false);
        var body = wordDoc.MainDocumentPart?.Document?.Body;
        if (body is null)
            return string.Empty;

        var sb = new StringBuilder();
        foreach (var element in body.ChildElements)
        {
            if (element is Paragraph paragraph)
            {
                var text = paragraph.InnerText.Trim();
                if (string.IsNullOrEmpty(text))
                    continue;

                var styleId = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value ?? string.Empty;
                if (styleId.StartsWith("Heading1", StringComparison.OrdinalIgnoreCase))
                    sb.AppendLine($"# {text}");
                else if (styleId.StartsWith("Heading2", StringComparison.OrdinalIgnoreCase))
                    sb.AppendLine($"## {text}");
                else if (styleId.StartsWith("Heading3", StringComparison.OrdinalIgnoreCase))
                    sb.AppendLine($"### {text}");
                else
                    sb.AppendLine(text);

                sb.AppendLine();
            }
            else if (element is Table table)
            {
                foreach (var row in table.Elements<TableRow>())
                {
                    var cells = row.Elements<TableCell>()
                        .Select(c => c.InnerText.Trim())
                        .Where(t => !string.IsNullOrEmpty(t));
                    var line = string.Join(" | ", cells);
                    if (!string.IsNullOrEmpty(line))
                        sb.AppendLine(line);
                }
                sb.AppendLine();
            }
        }
        return sb.ToString();
    }

    private static string ExtractFromPdf(Stream stream)
    {
        using var pdf = PdfDocument.Open(stream);
        var sb = new StringBuilder();
        foreach (var page in pdf.GetPages())
        {
            var pageText = page.Text?.Trim();
            if (!string.IsNullOrWhiteSpace(pageText))
            {
                sb.AppendLine(pageText);
                sb.AppendLine();
            }
        }
        return sb.ToString();
    }

    private static async Task<string> ExtractFromPlainTextAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    public static string NormalizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var unified = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        return MultiBlankLinesRegex.Replace(unified, "\n\n");
    }
}
