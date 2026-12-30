using System.Text.Json;

namespace ElectronicsStore.Api.Services.Catalog;

/// <summary>
/// Danh mục thông số chuẩn của cửa hàng. Dữ liệu cũ/seed dùng key tiếng Việt ("Màn hình", "Tần số quét"),
/// front-end đọc key tiếng Anh (screen, refreshRate...). Mọi API công khai trả thông số theo key chuẩn ở đây
/// để trang chi tiết, bảng so sánh và bộ lọc dùng chung một bộ dữ liệu.
/// </summary>
public static class SpecCatalog
{
    public sealed record SpecDefinition(string Key, string Label, IReadOnlyList<string> Aliases);

    public const string Screen = "screen";
    public const string Chip = "chip";
    public const string Ram = "ram";
    public const string Storage = "storage";
    public const string Battery = "battery";
    public const string RefreshRate = "refreshRate";
    public const string Connectivity = "connectivity";

    public const string Weight = "weight";
    /// <summary>Front-end chưa có nhãn cho "dimensions" nên giữ key tiếng Việt.</summary>
    public const string Size = "Kích thước";

    /// <summary>Thứ tự trong danh sách là thứ tự hiển thị gợi ý. Alias so sánh không phân biệt hoa thường, dấu, khoảng trắng.</summary>
    public static readonly IReadOnlyList<SpecDefinition> Definitions =
    [
        new(Screen, "Màn hình", ["screen", "display", "Màn hình"]),
        new(RefreshRate, "Tần số quét", ["refreshRate", "refresh rate", "Tần số quét", "Tần số quét màn hình"]),
        new(Chip, "Vi xử lý", ["chip", "cpu", "processor", "Bộ xử lý", "Vi xử lý", "Chip xử lý"]),
        new("gpu", "Card đồ họa", ["gpu", "Card đồ họa", "Đồ họa"]),
        new(Ram, "RAM", ["ram", "memory", "Bộ nhớ RAM"]),
        new(Storage, "Bộ nhớ trong", ["storage", "rom", "Bộ nhớ trong", "Ổ cứng", "Dung lượng lưu trữ"]),
        new(Battery, "Pin & Sạc", ["battery", "Pin", "Pin & Sạc", "Thời lượng pin", "Dung lượng pin"]),
        new("camera", "Camera", ["camera", "Camera sau"]),
        new("os", "Hệ điều hành", ["os", "operatingSystem", "Hệ điều hành"]),
        new(Connectivity, "Kết nối", ["connectivity", "Kết nối"]),
        new("waterResistance", "Kháng nước", ["waterResistance", "Chống nước", "Kháng nước"]),
        new(Weight, "Trọng lượng", ["weight", "Trọng lượng", "Khối lượng"]),
        new(Size, "Kích thước", ["dimensions", "size", "Kích thước"])
    ];

    private static readonly Dictionary<string, SpecDefinition> ByAlias = BuildAliasIndex();

    private static Dictionary<string, SpecDefinition> BuildAliasIndex()
    {
        var index = new Dictionary<string, SpecDefinition>(StringComparer.Ordinal);
        foreach (var definition in Definitions)
        {
            foreach (var alias in definition.Aliases.Append(definition.Key).Append(definition.Label))
            {
                index.TryAdd(AliasKey(alias), definition);
            }
        }
        return index;
    }

    /// <summary>"Tần số quét" / "tan so quet" / "refreshRate" → cùng một khóa tra cứu.</summary>
    private static string AliasKey(string key) => TextNormalizer.Compact(key).Replace("_", "").Replace("-", "");

    /// <summary>Định nghĩa chuẩn của một key bất kỳ (tiếng Việt hoặc tiếng Anh), null nếu không thuộc danh mục.</summary>
    public static SpecDefinition? Find(string key) =>
        string.IsNullOrWhiteSpace(key) ? null : ByAlias.GetValueOrDefault(AliasKey(key));

    /// <summary>Key chuẩn của một key bất kỳ; key lạ giữ nguyên.</summary>
    public static string CanonicalKey(string key) => Find(key)?.Key ?? key.Trim();

    /// <summary>Nhãn tiếng Việt để hiển thị; key lạ giữ nguyên.</summary>
    public static string LabelFor(string key) => Find(key)?.Label ?? key.Trim();

    /// <summary>
    /// Đổi mọi key về key chuẩn, giữ thứ tự xuất hiện. Nếu nhiều alias cùng trỏ về một key
    /// (ví dụ "Pin" và "Thời lượng pin") thì giữ giá trị không rỗng đầu tiên. Key không thuộc danh mục giữ nguyên.
    /// </summary>
    public static IReadOnlyDictionary<string, JsonElement> Normalize(IReadOnlyDictionary<string, JsonElement> specs)
    {
        var result = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var (rawKey, value) in specs)
        {
            // Số đo (widthMm...) trả riêng trong "dimensions", không hiện thành thông số cho khách
            if (string.IsNullOrWhiteSpace(rawKey) || DimensionParser.IsDimensionKey(rawKey))
            {
                continue;
            }

            var key = CanonicalKey(rawKey);
            if (!result.TryGetValue(key, out var existing) || IsEmpty(existing))
            {
                result[key] = value;
            }
        }
        return result;
    }

    private static bool IsEmpty(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => true,
        JsonValueKind.String => string.IsNullOrWhiteSpace(value.GetString()),
        JsonValueKind.Array => value.GetArrayLength() == 0,
        _ => false
    };
}
