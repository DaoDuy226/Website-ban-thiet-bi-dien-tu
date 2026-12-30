using System.Text.RegularExpressions;

namespace ElectronicsStore.Api.Services.Catalog;

/// <summary>
/// So một lựa chọn lọc ("16 GB", "120 Hz", "Wi-Fi 6") với chuỗi thông số theo từng từ, không theo ký tự:
/// "16 GB" khớp "8 GB / 16 GB DDR4" nhưng "6 GB" không khớp "16 GB"; "Wi-Fi 6" không khớp "Wi-Fi 6E".
/// Không phân biệt hoa thường, dấu, khoảng trắng và gạch nối ("120Hz" = "120 Hz").
/// </summary>
public sealed class SpecMatcher
{
    private static readonly Regex TokenPattern = new(@"\d+(?:\.\d+)*|[a-z]+", RegexOptions.CultureInvariant);

    // Các số dùng chung đơn vị: "8/12 GB" nghĩa là "8 GB/12 GB"
    private static readonly Regex SharedUnit = new(
        @"(\d+)(?=(?:\s*/\s*\d+)*\s*/\s*\d+\s*(gb|tb|hz)\b)", RegexOptions.CultureInvariant);

    private readonly List<Regex> _options;

    public SpecMatcher(string? csv) => _options = TextNormalizer.SplitCsv(csv).Select(BuildPattern).ToList();

    /// <summary>true nếu người dùng có chọn ít nhất một giá trị.</summary>
    public bool IsActive => _options.Count > 0;

    /// <summary>Thông số có chứa ít nhất một lựa chọn không.</summary>
    public bool Matches(string? text)
    {
        var normalized = SharedUnit.Replace(TextNormalizer.Normalize(text), "$1 $2");
        return normalized.Length > 0 && _options.Any(option => option.IsMatch(normalized));
    }

    private static Regex BuildPattern(string option)
    {
        var tokens = TokenPattern.Matches(TextNormalizer.Normalize(option)).Select(m => Regex.Escape(m.Value)).ToList();
        if (tokens.Count == 0)
        {
            return new Regex("(?!)");   // lựa chọn không có chữ hay số: không khớp gì
        }

        var pattern = @"(?<![a-z0-9.])" + string.Join(@"[\s-]*", tokens) + @"(?![a-z0-9]|\.\d)";
        return new Regex(pattern, RegexOptions.CultureInvariant);
    }
}
