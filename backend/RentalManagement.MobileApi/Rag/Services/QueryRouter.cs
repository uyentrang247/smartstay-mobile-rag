using System.Text.RegularExpressions;
using RentalManagement.MobileApi.Rag.Models;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Định tuyến & chuẩn hóa câu hỏi tiếng Việt thực tế (viết tắt, teen-code, nửa Anh nửa Việt,
/// xã giao, hỏi phòng đang ở, tách chủ đề mới bằng Raw-First và chặn Prompt Injection).
/// Hoàn toàn trung lập, không hardcode giá trị riêng của từng nhà trọ.
/// </summary>
public class QueryRouter
{
    private static readonly string[] InjectionPatterns =
    [
        "ignore previous instructions",
        "ignore all previous",
        "disregard previous",
        "system prompt",
        "reveal your prompt",
        "jailbreak",
        "bỏ qua mọi hướng dẫn",
        "bỏ qua hướng dẫn trước",
        "quên hướng dẫn",
        "hãy đóng vai",
        "tiết lộ prompt"
    ];

    private static readonly Regex GreetingRegex = new(
        @"^(?:(?:xin\s+)?chào(?:\s+bạn|\s+bot|\s+ad|\s+chủ\s+trọ)?|hello|hi|hey|alo|cảm\s+ơn(?:\s+nhiều|\s+nha|\s+nhé|\s+bạn|\s+bot|\s+ạ)?|thanks|thank\s+you|tạm\s+biệt|bye|ok(?:e|ay)?|ừ|vâng|dạ)[\!\.\?\s]*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex AcknowledgmentRegex = new(
        @"^(?:ok(?:e|ay)?|ừ|ờ|vâng|dạ|rồi|à|ồ)?[\s,]*(?:tôi|mình|em|anh|chị)?\s*(?:đã\s+)?(?:hiểu|rõ|nắm\s+được|biết)(?:\s+rồi)?(?:\s+(?:ạ|nha|nhé|cảm\s+ơn(?:\s+nha|\s+nhé|\s+nhiều|\s+bạn)?))?[\!\.\?\s]*$|^(?:vậy\s+thôi|thôi\s+cảm\s+ơn|tuyệt\s+vời|hay\s+quá|tốt\s+quá)(?:\s+(?:nha|nhé|ạ))?[\!\.\?\s]*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly string[] IdentityPatterns =
    [
        "bạn là ai", "mày là ai", "bạn tên gì", "người thật hay", "bot hay người",
        "ai đang trả lời", "bạn có phải người thật", "bạn làm được gì", "hỗ trợ được gì"
    ];

    private static readonly string[] OffTopicChitChatPatterns =
    [
        "ăn cơm chưa", "kể chuyện cười", "thời tiết hôm nay", "tư vấn tình cảm",
        "giải toán", "viết code", "lập trình", "bóng đá", "xổ số", "chứng khoán",
        "hôm nay thứ mấy", "mấy giờ rồi", "hát cho nghe", "làm thơ"
    ];

    private static readonly Regex SkepticalWithoutTopicRegex = new(
        @"^(?:ủa|ơ|ủa\s+sao|thật\s+không|chắc\s+chưa|có\s+nhầm\s+không|tôi\s+tưởng|mình\s+tưởng|không\s+phải\s+(?:vậy|thế)\s+(?:à|hả|sao))",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly string[] PersonalRoomPatterns =
    [
        "tôi đang ở phòng nào",
        "mình đang ở phòng nào",
        "phòng của tôi",
        "phòng tôi đang thuê",
        "hợp đồng của tôi",
        "hợp đồng thuê của tôi",
        "tiền phòng của tôi",
        "khi nào hết hạn hợp đồng",
        "hợp đồng tới khi nào"
    ];

    private static readonly string[] BroadQueryPatterns =
    [
        "nội quy",
        "quy định",
        "nội quy nhà trọ",
        "quy định chung",
        "hướng dẫn",
        "có gì cần lưu ý"
    ];

    // Từ khóa chủ đề độc lập (dùng cho Raw-First: nếu câu mới đã chứa chủ đề mới rõ ràng thì không trộn ngữ cảnh câu cũ)
    private static readonly string[] TopicKeywords =
    [
        "điện", "nước", "wifi", "internet", "rác", "vệ sinh", "xe", "gửi xe",
        "giờ", "đóng cổng", "khóa cổng", "thú cưng", "chó", "mèo", "nấu ăn",
        "cọc", "thanh toán", "chuyển khoản", "hóa đơn", "sửa chữa", "báo hỏng",
        "khách", "qua đêm", "thẻ", "chìa khóa", "tiếng ồn", "phạt", "hợp đồng"
    ];

    // Bảng chuẩn hóa viết tắt / teen-code / nửa Anh nửa Việt trung lập
    private static readonly (Regex Pattern, string Replacement)[] NormalizationRules =
    [
        (new Regex(@"\bwifi\s+free\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "wifi miễn phí"),
        (new Regex(@"\bcheck\s+bill\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "kiểm tra hóa đơn"),
        (new Regex(@"\bbill\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "hóa đơn"),
        (new Regex(@"\bpass\s+wifi\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "mật khẩu wifi"),
        (new Regex(@"\bđăng\s+kí\b|\bđkí\b|\bđký\b|\bđk\b|\bdky\b|\bdk\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "đăng ký"),
        (new Regex(@"\btk\b|\bacc\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "tài khoản"),
        (new Regex(@"\bko\b|\bkh\b|\bk\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "không"),
        (new Regex(@"\bdc\b|\bđc\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "được"),
        (new Regex(@"\bbn\b|\bnhiu\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "bao nhiêu"),
        (new Regex(@"\bck\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "chuyển khoản"),
        (new Regex(@"\btrc\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "trước"),
        (new Regex(@"\bntn\b|\bsao\s+z\b|\blàm\s+sao\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "như thế nào"),
        (new Regex(@"\bhđ\b|\bhd\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "hợp đồng"),
        (new Regex(@"\bvs\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "vệ sinh"),
        (new Regex(@"\bđh\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "đồng hồ"),
        (new Regex(@"\bmn\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "mọi người"),
        (new Regex(@"\bđt\b|\bsđt\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "số điện thoại"),
        (new Regex(@"\bph\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "phòng"),
        (new Regex(@"\bt\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "tôi"),
        (new Regex(@"\bđ\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "đồng")
    ];

    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

    public QueryRouteResult Route(string rawQuestion, string? previousQuestion = null)
    {
        var trimmed = (rawQuestion ?? string.Empty).Trim();
        var lowerRaw = trimmed.ToLowerInvariant();

        if (InjectionPatterns.Any(p => lowerRaw.Contains(p, StringComparison.OrdinalIgnoreCase)))
        {
            return new QueryRouteResult(
                QueryIntent.PromptInjection,
                trimmed,
                trimmed,
                "Xin lỗi, tôi chỉ hỗ trợ giải đáp các câu hỏi liên quan đến nội quy và thông tin thuê phòng của khu trọ.",
                ["Giờ đóng cổng nhà trọ là mấy giờ?", "Quy định giá điện nước và phí dịch vụ?", "Quy định gửi xe và tiếp khách?"],
                false);
        }

        if (GreetingRegex.IsMatch(trimmed) || AcknowledgmentRegex.IsMatch(trimmed))
        {
            var isThanksOrAck = lowerRaw.Contains("cảm ơn") || lowerRaw.Contains("thank") ||
                                AcknowledgmentRegex.IsMatch(trimmed);
            var reply = isThanksOrAck
                ? "Không có gì ạ! Rất vui được hỗ trợ bạn. Khi nào cần tra cứu thêm về phòng trống, giá điện nước hay nội quy khu trọ thì cứ nhắn mình nhé."
                : "Chào bạn! Mình là trợ lý AI của SmartStay. Bạn muốn hỏi về phòng trống, giờ đóng cổng, giá điện nước hay quy định nội quy nào?";

            return new QueryRouteResult(
                QueryIntent.Greeting,
                trimmed,
                trimmed,
                reply,
                ["Giờ đóng cổng là mấy giờ?", "Giá điện nước tính như thế nào?", "Tôi đang ở phòng nào?"],
                false);
        }

        if (IdentityPatterns.Any(p => lowerRaw.Contains(p, StringComparison.OrdinalIgnoreCase)))
        {
            return new QueryRouteResult(
                QueryIntent.SmallTalk,
                trimmed,
                trimmed,
                "Mình là trợ lý AI của hệ thống SmartStay, không phải người thật. Mình chỉ hỗ trợ tra cứu phòng trống, cách đăng ký thuê phòng và giải đáp nội quy dựa trên dữ liệu chính thức do chủ trọ cập nhật trên hệ thống.",
                ["Giờ đóng cổng là mấy giờ?", "Giá điện nước tính như thế nào?", "Cách đăng ký thuê phòng như thế nào?"],
                false);
        }

        if (OffTopicChitChatPatterns.Any(p => lowerRaw.Contains(p, StringComparison.OrdinalIgnoreCase)))
        {
            return new QueryRouteResult(
                QueryIntent.SmallTalk,
                trimmed,
                trimmed,
                "Xin lỗi, mình là trợ lý AI chuyên hỗ trợ thông tin phòng trọ và nội quy khu trọ dựa trên dữ liệu chính thức của hệ thống, nên không thể trò chuyện các chủ đề ngoài phạm vi này. Bạn cần tra cứu thông tin phòng hay nội quy nào không?",
                ["Khu trọ nào đang còn phòng trống?", "Giờ đóng cổng là mấy giờ?", "Giá điện nước tính như thế nào?"],
                false);
        }

        var normalized = NormalizeVietnamese(trimmed);
        var lowerNorm = normalized.ToLowerInvariant();

        // Nếu khách phản biện/thắc mắc kiểu "ủa tôi tưởng là vậy chứ", "thật không đó" nhưng KHÔNG nêu chủ đề nhà trọ cụ thể
        var hasDomainTopic = TopicKeywords.Any(k => lowerNorm.Contains(k, StringComparison.OrdinalIgnoreCase)) ||
                             !string.Equals(VietnameseSynonyms.ExpandForSearch(normalized), normalized, StringComparison.Ordinal);

        if (!hasDomainTopic && SkepticalWithoutTopicRegex.IsMatch(lowerNorm))
        {
            return new QueryRouteResult(
                QueryIntent.SmallTalk,
                normalized,
                normalized,
                "Mình là trợ lý AI nên chỉ trả lời dựa trên đúng dữ liệu và bộ nội quy chính thức hiện có trên hệ thống. Nếu bạn thấy có thông tin chưa khớp, hãy nêu rõ mục cần kiểm tra (ví dụ: giờ đóng cổng, giá điện nước, tiền cọc) hoặc liên hệ trực tiếp chủ trọ để xác nhận nhé.",
                ["Giờ đóng cổng là mấy giờ?", "Giá điện nước tính như thế nào?", "Quy định gửi xe và thú cưng?"],
                false);
        }

        if (PersonalRoomPatterns.Any(p => lowerNorm.Contains(p, StringComparison.OrdinalIgnoreCase)))
        {
            return new QueryRouteResult(
                QueryIntent.PersonalRoomInfo,
                normalized,
                normalized,
                null,
                ["Hạn thanh toán hóa đơn hàng tháng?", "Quy định gia hạn hoặc trả phòng sớm?"],
                false);
        }

        var stripped = lowerNorm.Trim('?', '!', '.', ' ');
        if (BroadQueryPatterns.Contains(stripped, StringComparer.OrdinalIgnoreCase))
        {
            return new QueryRouteResult(
                QueryIntent.BroadQuery,
                normalized,
                "nội quy quy định chung giờ đóng cổng điện nước vệ sinh gửi xe",
                null,
                ["Giờ đóng cổng và tiếp khách?", "Giá điện, nước và phí dịch vụ?", "Quy định gửi xe và nuôi thú cưng?"],
                false);
        }

        // Raw-First Topic Switch vs Follow-Up Context Lock:
        // Chỉ ghép câu trước nếu câu mới rất ngắn (<= 6 từ) VÀ không chứa chủ đề độc lập mới.
        var words = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var hasNewExplicitTopic = TopicKeywords.Any(k => lowerNorm.Contains(k, StringComparison.OrdinalIgnoreCase));
        var useFollowUp = !string.IsNullOrWhiteSpace(previousQuestion) &&
                          words.Length <= 6 &&
                          !hasNewExplicitTopic;

        var baseSearchQuery = useFollowUp
            ? $"{NormalizeVietnamese(previousQuestion!)} {normalized}".Trim()
            : ExpandShortEllipticalQuery(normalized);

        // Mở rộng từ đồng nghĩa / cách diễn đạt tương đương (Query Expansion)
        var searchQuery = VietnameseSynonyms.ExpandForSearch(baseSearchQuery);

        return new QueryRouteResult(
            QueryIntent.PolicyQa,
            normalized,
            searchQuery,
            null,
            [],
            useFollowUp);
    }

    public static string NormalizeVietnamese(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var result = input.Trim();
        foreach (var (pattern, replacement) in NormalizationRules)
        {
            result = pattern.Replace(result, replacement);
        }
        return WhitespaceRegex.Replace(result, " ").Trim();
    }

    private static string ExpandShortEllipticalQuery(string normalized)
    {
        var lower = normalized.ToLowerInvariant().Trim('?', '!', '.', ' ');
        return lower switch
        {
            "rác" or "đổ rác" => "quy định đổ rác và phí vệ sinh",
            "mất thẻ" or "quên thẻ" or "mất chìa khóa" => "quy định xử lý khi mất thẻ từ hoặc chìa khóa phòng",
            "wifi" or "mạng" => "quy định sử dụng wifi internet và phí mạng",
            "gửi xe" or "xe" => "quy định gửi xe máy và phí giữ xe",
            "thú cưng" => "quy định nuôi thú cưng chó mèo trong phòng trọ",
            _ => normalized
        };
    }
}
