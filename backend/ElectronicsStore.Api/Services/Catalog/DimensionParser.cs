using System.Globalization;
using System.Text.Json;
using ElectronicsStore.Api.Dtos.Catalog;

namespace ElectronicsStore.Api.Services.Catalog;

/// <summary>
/// Đọc và ghi số đo trong cột JSON Products.Specifications (widthMm, heightMm, thicknessMm, weightG, screenInch, formFactor).
/// Dữ liệu thiếu hoặc sai không bao giờ gây lỗi: thiếu một trong ba chiều thì trả null, số đo phụ sai thì bỏ qua.
/// </summary>
public static class DimensionParser
{
    public const string WidthMm = "widthMm";
    public const string HeightMm = "heightMm";
    public const string ThicknessMm = "thicknessMm";
    public const string WeightG = "weightG";
    public const string ScreenInch = "screenInch";
    public const string FormFactor = "formFactor";

    private const double MaxMm = 1000;
    private const double MaxGram = 100_000;
    private const double MaxInch = 100;

    private static readonly HashSet<string> Keys = new(StringComparer.OrdinalIgnoreCase)
        { WidthMm, HeightMm, ThicknessMm, WeightG, ScreenInch, FormFactor };

    private static readonly HashSet<string> FormFactors = new(StringComparer.Ordinal)
        { "phone", "laptop", "tablet", "watch", "accessory" };

    private static readonly Dictionary<string, string> FormFactorByCategory = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dien-thoai"] = "phone",
        ["laptop"] = "laptop",
        ["may-tinh-bang"] = "tablet",
        ["dong-ho-thong-minh"] = "watch",
        ["phu-kien"] = "accessory"
    };

    /// <summary>Key này là số đo, không phải thông số để hiện trong bảng cho khách.</summary>
    public static bool IsDimensionKey(string key) => Keys.Contains(key.Trim());

    /// <param name="specificationsJson">Nội dung cột Products.Specifications.</param>
    /// <param name="categorySlug">Dùng để suy ra kiểu dáng khi JSON chưa ghi formFactor.</param>
    public static ProductDimensionsDto? Parse(string? specificationsJson, string? categorySlug = null) =>
        Parse(SpecParser.Parse(specificationsJson), categorySlug);

    public static ProductDimensionsDto? Parse(
        IReadOnlyDictionary<string, JsonElement> specs, string? categorySlug = null)
    {
        if (ReadNumber(specs, WidthMm, MaxMm) is not double width
            || ReadNumber(specs, HeightMm, MaxMm) is not double height
            || ReadNumber(specs, ThicknessMm, MaxMm) is not double thickness)
        {
            return null;
        }

        return new ProductDimensionsDto(
            width,
            height,
            thickness,
            ReadNumber(specs, WeightG, MaxGram),
            ReadNumber(specs, ScreenInch, MaxInch),
            ReadFormFactor(specs) ?? FormFactorByCategory.GetValueOrDefault(categorySlug ?? string.Empty));
    }

    /// <summary>Thông số không gồm số đo, để hiện trong form admin (số đo có ô nhập riêng).</summary>
    public static IReadOnlyDictionary<string, JsonElement> WithoutDimensions(
        IReadOnlyDictionary<string, JsonElement> specs) =>
        specs.Where(s => !IsDimensionKey(s.Key)).ToDictionary(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// JSON để lưu vào Products.Specifications: thông số thường + số đo. Số đo nằm lẫn trong specs bị bỏ,
    /// vì chỉ số đo đã kiểm tra (tham số dimensions) mới được ghi. Không còn gì thì trả null.
    /// </summary>
    public static string? Write(IEnumerable<KeyValuePair<string, JsonElement>>? specs, ProductDimensionsDto? dimensions)
    {
        var result = new Dictionary<string, object?>();
        foreach (var (key, value) in specs ?? [])
        {
            if (!IsDimensionKey(key))
            {
                result[key] = value;
            }
        }

        if (dimensions is not null)
        {
            result[WidthMm] = dimensions.WidthMm;
            result[HeightMm] = dimensions.HeightMm;
            result[ThicknessMm] = dimensions.ThicknessMm;
            if (dimensions.WeightG is double weight) result[WeightG] = weight;
            if (dimensions.ScreenInch is double screen) result[ScreenInch] = screen;
            if (dimensions.FormFactor is string formFactor) result[FormFactor] = formFactor;
        }

        return result.Count == 0 ? null : JsonSerializer.Serialize(result);
    }

    /// <summary>"147,6 × 71,6 × 7,8 mm" (dài × rộng × dày).</summary>
    public static string? FormatSize(ProductDimensionsDto? d) =>
        d is null ? null : $"{Number(d.HeightMm)} × {Number(d.WidthMm)} × {Number(d.ThicknessMm)} mm";

    /// <summary>"170 g", từ 1000 g trở lên thì "1,7 kg".</summary>
    public static string? FormatWeight(ProductDimensionsDto? d)
    {
        if (d?.WeightG is not double gram)
        {
            return null;
        }
        return gram >= 1000 ? $"{Number(gram / 1000)} kg" : $"{Number(gram)} g";
    }

    private static string Number(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');

    private static string? ReadFormFactor(IReadOnlyDictionary<string, JsonElement> specs)
    {
        if (!specs.TryGetValue(FormFactor, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }
        var text = value.GetString()!.Trim().ToLowerInvariant();
        return FormFactors.Contains(text) ? text : null;
    }

    /// <summary>Nhận số (71.6) hoặc chuỗi số ("71.6", "71,6"). Không phải số, &lt;= 0 hoặc vượt giới hạn thì trả null.</summary>
    private static double? ReadNumber(IReadOnlyDictionary<string, JsonElement> specs, string key, double max)
    {
        if (!specs.TryGetValue(key, out var value))
        {
            return null;
        }

        double number = 0;
        var ok = value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetDouble(out number),
            JsonValueKind.String => double.TryParse(value.GetString()!.Trim().Replace(',', '.'),
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out number),
            _ => false
        };
        return ok && number > 0 && number <= max ? number : null;
    }
}
