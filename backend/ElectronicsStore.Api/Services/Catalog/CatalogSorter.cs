using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Services.Catalog;

/// <summary>Một sản phẩm khớp bộ lọc, kèm các biến thể khớp.</summary>
public sealed record CatalogMatch(CatalogProductRow Row, IReadOnlyList<ProductVariant> Variants);

/// <summary>Sắp xếp danh sách sản phẩm. Giá và % giảm tính theo giá khách thật sự trả (có flash sale).</summary>
public static class CatalogSorter
{
    /// <summary>Kiểu sắp xếp có cần số đã bán không ("featured" là mặc định).</summary>
    public static bool NeedsSoldCount(string? sort) =>
        sort is not ("price-asc" or "price-desc" or "newest" or "rating-desc" or "discount-desc");

    /// <summary>Kiểu sắp xếp có cần điểm đánh giá không.</summary>
    public static bool NeedsRating(string? sort) => sort == "rating-desc" || NeedsSoldCount(sort);

    public static List<CatalogMatch> Sort(IEnumerable<CatalogMatch> list, string? sort) => (sort switch
    {
        "price-asc" => list.OrderBy(MinPrice),
        "price-desc" => list.OrderByDescending(MinPrice),
        "newest" => list.OrderByDescending(x => x.Row.Product.CreatedAt).ThenByDescending(x => x.Row.Product.Id),
        "rating-desc" => list.OrderByDescending(x => x.Row.Rating).ThenByDescending(x => x.Row.ReviewCount),
        "discount-desc" => list.OrderByDescending(MaxDiscount),
        // "featured" (Phổ biến): bán chạy trước, rồi điểm đánh giá
        _ => list.OrderByDescending(x => x.Row.SoldCount).ThenByDescending(x => x.Row.Rating)
    }).ThenBy(x => x.Row.Product.Id).ToList();

    private static long MinPrice(CatalogMatch x) =>
        x.Variants.Count > 0 ? x.Variants.Min(v => x.Row.PriceOf(v)) : long.MaxValue;

    private static int MaxDiscount(CatalogMatch x) =>
        x.Variants.Count > 0 ? x.Variants.Max(v => x.Row.DiscountOf(v)) : 0;
}
