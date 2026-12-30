using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Marketing;

namespace ElectronicsStore.Api.Services.Catalog;

/// <summary>Đổi entity sang DTO trả cho front-end. Ảnh "/uploads/..." được đổi thành link đầy đủ.</summary>
public static class CatalogMapper
{
    public static ProductVariantDto ToDto(
        this ProductVariant v, HttpRequest request, ActiveFlashSalePrice? flash = null) => new(
        v.Id,
        v.Name,
        v.Sku,
        v.Color,
        v.Storage,
        v.Price,
        v.OriginalPrice,
        v.StockQuantity,
        request.ToAbsoluteUrl(v.ImageUrl),
        flash is null
            ? null
            : new VariantFlashSaleDto(
                flash.FlashSaleId,
                flash.SalePrice,
                FlashSalePricing.DiscountPercent(v.Price, flash.SalePrice),
                Math.Min(flash.Remaining, v.StockQuantity),
                FlashSalePricing.AsUtc(flash.EndsAt)),
        VariantColors.HexFor(v.Color));

    /// <summary>Giá flash sale thấp nhất và giờ kết thúc sớm nhất trong các biến thể, null nếu không có.</summary>
    public static (long? Price, DateTime? EndsAt) FlashSummary(CatalogProductRow row, IEnumerable<ProductVariant> variants)
    {
        var flashes = variants.Select(v => row.FlashFor(v)).OfType<ActiveFlashSalePrice>().ToList();
        if (flashes.Count == 0)
        {
            return (null, null);
        }

        return (flashes.Min(f => f.SalePrice), FlashSalePricing.AsUtc(flashes.Min(f => f.EndsAt)));
    }

    public static int DiscountPercent(ProductVariant v) =>
        v.OriginalPrice is long original && original > v.Price && original > 0
            ? (int)Math.Round((original - v.Price) * 100d / original)
            : 0;

    /// <summary>Biến thể chọn sẵn: rẻ nhất còn hàng (tính cả flash sale), không có thì rẻ nhất.</summary>
    public static ProductVariant? PickDefault(CatalogProductRow row, IReadOnlyList<ProductVariant> variants) =>
        variants.Where(v => v.StockQuantity > 0).MinBy(v => row.PriceOf(v)) ?? variants.MinBy(v => row.PriceOf(v));

    public static ProductListItemDto ToListItem(
        CatalogProductRow row, IReadOnlyList<ProductVariant> matching, HttpRequest request)
    {
        var p = row.Product;
        // Không có biến thể khớp (ví dụ gọi từ wishlist) thì dùng tất cả biến thể đang bán
        IReadOnlyList<ProductVariant> pool = matching.Count > 0 ? matching : p.Variants.ToList();
        var defaultVariant = PickDefault(row, pool);
        var (flashPrice, flashEndsAt) = FlashSummary(row, pool);

        return new ProductListItemDto(
            p.Id,
            p.Name,
            p.Slug,
            p.Category.Slug,
            p.Category.Name,
            p.Brand.Slug,
            p.Brand.Name,
            p.ShortDescription,
            request.ToAbsoluteUrl(p.ThumbnailUrl),
            pool.Count > 0 ? pool.Min(v => v.Price) : 0,
            pool.Count > 0 ? pool.Max(v => DiscountPercent(v)) : 0,
            p.Variants.Any(v => v.StockQuantity > 0),
            row.Rating,
            row.ReviewCount,
            row.SoldCount,
            p.CreatedAt,
            row.Specs,
            pool.Select(v => v.ToDto(request, row.FlashFor(v))).ToList(),
            defaultVariant?.ToDto(request, row.FlashFor(defaultVariant)),
            flashPrice,
            flashEndsAt);
    }
}
