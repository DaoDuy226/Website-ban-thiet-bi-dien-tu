using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Dtos.Marketing;
using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Services.Marketing;

public static class FlashSaleMapper
{
    public const string Running = "running";
    public const string Upcoming = "upcoming";
    public const string Ended = "ended";
    public const string Inactive = "inactive";

    public static string StatusOf(FlashSale sale, DateTime utcNow) =>
        sale.EndsAt <= utcNow ? Ended
        : !sale.IsActive ? Inactive
        : sale.StartsAt > utcNow ? Upcoming
        : Running;

    /// <summary>Cần Items → ProductVariant → Product đã được Include.</summary>
    public static FlashSaleItemDto ToItemDto(FlashSaleItem item, HttpRequest request)
    {
        var v = item.ProductVariant;
        var p = v.Product;
        var remaining = Math.Max(0, Math.Min(item.Quantity - item.SoldCount, v.StockQuantity));

        return new FlashSaleItemDto(
            item.Id,
            p.Id,
            p.Name,
            p.Slug,
            request.ToAbsoluteUrl(v.ImageUrl ?? p.ThumbnailUrl),
            v.Id,
            v.Name,
            v.Sku,
            v.Price,
            item.SalePrice,
            FlashSalePricing.DiscountPercent(v.Price, item.SalePrice),
            item.Quantity,
            item.SoldCount,
            remaining,
            v.StockQuantity);
    }

    public static FlashSaleDetailDto ToDetailDto(FlashSale sale, DateTime utcNow, HttpRequest request) => new(
        sale.Id,
        sale.Name,
        FlashSalePricing.AsUtc(sale.StartsAt),
        FlashSalePricing.AsUtc(sale.EndsAt),
        sale.IsActive,
        StatusOf(sale, utcNow),
        FlashSalePricing.AsUtc(sale.CreatedAt),
        sale.UpdatedAt is DateTime updated ? FlashSalePricing.AsUtc(updated) : null,
        sale.Items
            .OrderBy(i => i.ProductVariant.Product.Name)
            .ThenBy(i => i.ProductVariant.Name)
            .Select(i => ToItemDto(i, request))
            .ToList());
}
