using System.Text.RegularExpressions;
using ElectronicsStore.Api.Services.Catalog;

namespace ElectronicsStore.Api.Common;

public static partial class SlugHelper
{
    /// <summary>
    /// Tạo slug từ tên: "Điện thoại & Máy tính bảng" → "dien-thoai-may-tinh-bang".
    /// Bỏ dấu, đổi đ → d, chỉ giữ a-z, 0-9 và dấu gạch ngang.
    /// </summary>
    public static string ToSlug(string? text)
    {
        var normalized = TextNormalizer.Normalize(text);
        var slug = NonSlugChars().Replace(normalized, "-").Trim('-');
        return slug.Length > 120 ? slug[..120].TrimEnd('-') : slug;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugChars();
}
