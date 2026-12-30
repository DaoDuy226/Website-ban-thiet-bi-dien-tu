using System.Globalization;
using System.Text;
using System.Text.Json;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Marketing;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Services.Catalog;

/// <summary>Một sản phẩm đã nạp vào bộ nhớ, kèm số liệu tính sẵn để lọc và sắp xếp.</summary>
public sealed class CatalogProductRow
{
    public required Product Product { get; init; }
    /// <summary>
    /// Thông số đã đọc từ cột JSON Specifications và đổi về key chuẩn của <see cref="SpecCatalog"/>
    /// ("Màn hình" → screen, "Tần số quét" → refreshRate...). Tên key không phân biệt hoa thường.
    /// </summary>
    public required IReadOnlyDictionary<string, JsonElement> Specs { get; init; }
    public double Rating { get; init; }
    public int ReviewCount { get; init; }
    public int SoldCount { get; init; }
    /// <summary>Giá flash sale đang chạy theo VariantId (chỉ biến thể đang có flash sale).</summary>
    public IReadOnlyDictionary<int, ActiveFlashSalePrice> FlashSales { get; init; } =
        new Dictionary<int, ActiveFlashSalePrice>();

    /// <summary>Giá flash sale của biến thể, null nếu không có hoặc biến thể đã hết hàng.</summary>
    public ActiveFlashSalePrice? FlashFor(ProductVariant variant) =>
        variant.StockQuantity > 0 && FlashSales.TryGetValue(variant.Id, out var flash) ? flash : null;
}

/// <summary>
/// Nạp sản phẩm đang bán (kèm danh mục, hãng, biến thể đang bán, số đã bán, điểm đánh giá).
/// Cửa hàng demo chỉ vài chục sản phẩm nên nạp hết rồi lọc trong bộ nhớ cho đơn giản,
/// và để lọc được theo thông số nằm trong cột JSON.
/// </summary>
public static class CatalogReader
{
    public static async Task<List<CatalogProductRow>> LoadActiveAsync(
        AppDbContext db, CancellationToken ct, IReadOnlyCollection<int>? onlyIds = null)
    {
        var query = db.Products
            .AsNoTracking()
            .Where(p => p.IsActive && p.Category.IsActive && p.Variants.Any(v => v.IsActive));

        if (onlyIds is not null)
        {
            var ids = onlyIds.ToList();
            query = query.Where(p => ids.Contains(p.Id));
        }

        var products = await query
            .Include(p => p.Category).ThenInclude(c => c.Parent)
            .Include(p => p.Brand)
            .Include(p => p.Variants.Where(v => v.IsActive).OrderBy(v => v.Price))
            .AsSplitQuery()
            .ToListAsync(ct);

        var productIds = products.Select(p => p.Id).ToList();

        // Số lượng đã bán = tổng số lượng trong các đơn chưa hủy
        var sold = await db.OrderItems
            .AsNoTracking()
            .Where(i => productIds.Contains(i.ProductId) && i.Order.OrderStatus != OrderStatus.Cancelled)
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(i => i.Quantity) })
            .ToDictionaryAsync(x => x.ProductId, x => x.Quantity, ct);

        var ratings = await LoadRatingsAsync(db, productIds, ct);

        var variantIds = products.SelectMany(p => p.Variants).Select(v => v.Id).ToList();
        var flashSales = await FlashSalePricing.LoadActivePricesAsync(db, variantIds, DateTime.UtcNow, ct);

        return products
            .Select(p =>
            {
                ratings.TryGetValue(p.Id, out var rating);
                return new CatalogProductRow
                {
                    Product = p,
                    Specs = SpecCatalog.Normalize(SpecParser.Parse(p.Specifications)),
                    SoldCount = sold.GetValueOrDefault(p.Id),
                    Rating = rating.Average,
                    ReviewCount = rating.Count,
                    FlashSales = flashSales
                };
            })
            .ToList();
    }

    /// <summary>Điểm trung bình (làm tròn 1 chữ số) và số đánh giá của từng sản phẩm.</summary>
    private static async Task<Dictionary<int, (double Average, int Count)>> LoadRatingsAsync(
        AppDbContext db, List<int> productIds, CancellationToken ct)
    {
        var stats = await db.Reviews
            .AsNoTracking()
            .Where(r => productIds.Contains(r.ProductId))
            .GroupBy(r => r.ProductId)
            .Select(g => new { ProductId = g.Key, Average = g.Average(r => (double)r.Rating), Count = g.Count() })
            .ToListAsync(ct);

        return stats.ToDictionary(x => x.ProductId, x => (Math.Round(x.Average, 1), x.Count));
    }
}

/// <summary>Đọc cột Specifications (chuỗi JSON) thành từ điển key → giá trị.</summary>
public static class SpecParser
{
    private static readonly IReadOnlyDictionary<string, JsonElement> Empty =
        new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyDictionary<string, JsonElement> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
            return raw is null
                ? Empty
                : new Dictionary<string, JsonElement>(raw, StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    /// <summary>Giá trị của một thông số dưới dạng danh sách chuỗi (mảng JSON → nhiều phần tử).</summary>
    public static IReadOnlyList<string> Values(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => [value.GetString() ?? string.Empty],
        JsonValueKind.Array => value.EnumerateArray().Select(ToText).ToList(),
        JsonValueKind.Null or JsonValueKind.Undefined => [],
        _ => [value.ToString()]
    };

    /// <summary>Giá trị hiển thị, mảng nối bằng dấu phẩy. Dùng cho bảng so sánh.</summary>
    public static string ToText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.Array => string.Join(", ", value.EnumerateArray().Select(ToText)),
        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
        _ => value.ToString()
    };

    /// <summary>Tìm thông số theo nhiều tên có thể có (key tiếng Anh của front-end hoặc key tiếng Việt của dữ liệu mẫu).</summary>
    public static IReadOnlyList<string> Find(IReadOnlyDictionary<string, JsonElement> specs, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (specs.TryGetValue(key, out var value))
            {
                return Values(value);
            }
        }
        return [];
    }
}

/// <summary>Chuẩn hóa chữ để so sánh: bỏ dấu tiếng Việt, chữ thường.</summary>
public static class TextNormalizer
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var decomposed = text.Trim().ToLowerInvariant()
            .Replace('đ', 'd')
            .Normalize(NormalizationForm.FormD);

        var builder = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(ch);
            }
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Bỏ dấu và bỏ khoảng trắng: "8 GB (demo)" → "8gb(demo)". Dùng để so thông số.</summary>
    public static string Compact(string? text) => Normalize(text).Replace(" ", string.Empty);

    public static List<string> SplitCsv(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
}
