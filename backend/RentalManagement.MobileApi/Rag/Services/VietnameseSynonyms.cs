using System.Text.RegularExpressions;

namespace RentalManagement.MobileApi.Rag.Services;

/// <summary>
/// Từ điển đồng nghĩa / cách diễn đạt tương đương tiếng Việt cho miền nhà trọ.
/// Giúp RAG nhận diện câu hỏi gần nghĩa (Query Expansion cho Retrieval và chuẩn hóa cho EvidenceCoverage)
/// kể cả khi người dùng diễn đạt khác hoàn toàn từ ngữ trong văn bản nội quy.
/// </summary>
public static class VietnameseSynonyms
{
    public sealed record SynonymGroup(
        string CanonicalToken,
        string SearchExpansion,
        string[] DiacriticFreePhrases);

    // Mỗi nhóm gồm: (1) mã chuẩn dùng so khớp bằng chứng, (2) cụm từ mở rộng cho tìm kiếm, (3) các cách nói gần nghĩa không dấu.
    public static readonly IReadOnlyList<SynonymGroup> Groups =
    [
        new("dongcong", "giờ đóng cổng mở cổng ra vào",
            ["dong cong", "mo cong", "khoa cong", "khoa cua", "dong cua", "ve khuya", "ve muon", "gio gioi nghiem", "ra vao ban dem"]),

        new("guixe", "gửi xe máy phí gửi xe nhà xe",
            ["gui xe", "de xe", "giu xe", "bai xe", "nha xe", "cho dau xe", "xe may"]),

        new("thucung", "nuôi thú cưng chó mèo",
            ["thu cung", "vat nuoi", "dong vat", "cho meo", "nuoi cun", "cun con", "nuoi pet", "nuoi boss"]),

        new("quadem", "khách ở lại qua đêm tạm trú phụ thu",
            ["qua dem", "ngu nho", "ngu lai", "o nho", "o ke", "o lai dem", "ban toi choi", "nguoi than len choi", "tam tru"]),

        new("dorac", "đổ rác thùng rác vệ sinh",
            ["do rac", "vut rac", "bo rac", "gom rac", "thu rac", "don rac", "thung rac"]),

        new("matthe", "mất thẻ từ chìa khóa làm lại",
            ["mat the", "rot the", "hu the", "quen the", "lam lai the", "mat chia khoa", "quen chia", "danh chia", "the tu"]),

        new("thanhtoan", "thanh toán hóa đơn chuyển khoản hạn đóng tiền",
            ["thanh toan", "chuyen khoan", "dong tien", "nop tien", "han chot", "tre han", "qua han", "tien tro", "tien phong", "hoa don"]),

        new("hoancoc", "trả phòng báo trước hoàn trả tiền cọc",
            ["hoan coc", "tra coc", "lay lai coc", "rut coc", "mat coc", "tra phong", "don di", "chuyen di", "nghi tro", "huy hop dong"]),

        new("nauan", "nấu ăn bếp gas bếp từ",
            ["nau an", "nau com", "nau do an", "bep gas", "bep ga", "bep tu", "bep dien"]),

        new("wifi", "wifi internet phí dịch vụ mạng",
            ["wifi", "wi fi", "internet", "tien mang", "cuoc mang", "mang yeu", "mang lag", "phi mang"]),

        new("dangky", "cách đăng ký thuê phòng xem phòng ký hợp đồng tạo tài khoản",
            ["dang ky", "dang ki", "dat phong", "thue phong", "xem phong", "tao tai khoan", "lap tai khoan", "lay tai khoan", "ky hop dong", "cach thue", "quy trinh thue", "huong dan thue"]),

        new("suachua", "báo hỏng sửa chữa thiết bị liên hệ chủ trọ",
            ["bao hong", "sua chua", "hu hong", "ri nuoc", "mat dien", "lien he chu tro", "so dien thoai chu tro", "goi chu tro"])
    ];

    /// <summary>
    /// Mở rộng truy vấn tìm kiếm bằng từ khóa chuẩn khi câu hỏi dùng cách diễn đạt gần nghĩa.
    /// Ví dụ: "Tối mấy giờ khóa cửa?" -> "Tối mấy giờ khóa cửa? giờ đóng cổng mở cổng ra vào"
    /// </summary>
    public static string ExpandForSearch(string normalizedQuestion)
    {
        if (string.IsNullOrWhiteSpace(normalizedQuestion))
            return string.Empty;

        var plain = " " + Regex.Replace(EvidenceCoverage.RemoveDiacritics(normalizedQuestion), @"[^a-z0-9]+", " ").Trim() + " ";
        var additions = new List<string>();

        foreach (var group in Groups)
        {
            if (group.DiacriticFreePhrases.Any(p => plain.Contains(" " + p + " ", StringComparison.Ordinal)))
            {
                additions.Add(group.SearchExpansion);
            }
        }

        return additions.Count == 0
            ? normalizedQuestion.Trim()
            : $"{normalizedQuestion.Trim()} {string.Join(' ', additions)}";
    }

    /// <summary>
    /// Chuẩn hóa các cụm từ đồng nghĩa trong văn bản không dấu về cùng 1 mã chuẩn (CanonicalToken)
    /// để EvidenceCoverage nhận diện đúng câu đồng nghĩa.
    /// </summary>
    public static string CanonicalizeForCoverage(string diacriticFreeText)
    {
        if (string.IsNullOrWhiteSpace(diacriticFreeText))
            return string.Empty;

        var result = diacriticFreeText;
        foreach (var group in Groups)
        {
            foreach (var phrase in group.DiacriticFreePhrases)
            {
                result = Regex.Replace(
                    result,
                    $@"\b{Regex.Escape(phrase)}\b",
                    group.CanonicalToken,
                    RegexOptions.CultureInvariant);
            }
        }

        return result;
    }
}
