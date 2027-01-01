using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Services.Marketing;

/// <summary>Giá flash sale đang áp dụng cho một biến thể.</summary>
public sealed record ActiveFlashSalePrice(
    int FlashSaleId,
    int FlashSaleItemId,
    long SalePrice,
    // Số suất giá sale còn lại (Quantity - SoldCount), chưa tính tồn kho
    int Remaining,
    DateTime EndsAt);

/// <summary>
/// Các hàm dùng chung về flash sale:
/// - Trang sản phẩm, so sánh: lấy giá flash sale đang chạy của các biến thể.
/// - Giỏ hàng / đặt hàng (phần của Nguyễn Trường Nguyên): lấy giá, giữ suất khi đặt, trả suất khi hủy.
/// </summary>
public static class FlashSalePricing
{
    public static ActiveFlashSalePrice? SelectApplicablePrice(
        IEnumerable<ActiveFlashSalePrice> flashSalePrices, int quantity)
    {
        return quantity > 0
            ? flashSalePrices.Where(price => price.Remaining >= quantity).MinBy(price => price.SalePrice)
            : null;
    }

    /// <summary>
    /// Giá flash sale đang chạy (IsActive, StartsAt ≤ now &lt; EndsAt, còn suất) theo từng biến thể.
    /// Biến thể không có flash sale thì không có trong kết quả.
    /// </summary>
    public static Task<Dictionary<int, ActiveFlashSalePrice>> LoadActivePricesAsync(
        AppDbContext db, IReadOnlyCollection<int> variantIds, DateTime utcNow, CancellationToken ct) =>
        LoadActivePricesAsync(
            db, variantIds.Distinct().ToDictionary(variantId => variantId, _ => 1), utcNow, ct);

    public static async Task<Dictionary<int, ActiveFlashSalePrice>> LoadActivePricesAsync(
        AppDbContext db, IReadOnlyDictionary<int, int> variantQuantities, DateTime utcNow, CancellationToken ct)
    {
        if (variantQuantities.Count == 0)
        {
            return new Dictionary<int, ActiveFlashSalePrice>();
        }

        var ids = variantQuantities.Keys.ToList();
        return await SelectPricesAsync(
            ActiveItems(db, utcNow).Where(i => ids.Contains(i.ProductVariantId)),
            variantId => variantQuantities.GetValueOrDefault(variantId), ct);
    }

    /// <summary>Giá flash sale đang chạy của toàn bộ biến thể đang bán (trang danh mục), không cần gửi danh sách id.</summary>
    public static Task<Dictionary<int, ActiveFlashSalePrice>> LoadAllActivePricesAsync(
        AppDbContext db, DateTime utcNow, CancellationToken ct) =>
        SelectPricesAsync(ActiveItems(db, utcNow), _ => 1, ct);

    private static IQueryable<FlashSaleItem> ActiveItems(AppDbContext db, DateTime utcNow) =>
        db.FlashSaleItems
            .AsNoTracking()
            .Where(i => i.FlashSale.IsActive
                        && i.FlashSale.StartsAt <= utcNow
                        && i.FlashSale.EndsAt > utcNow
                        && i.SalePrice > 0
                        && i.SalePrice < i.ProductVariant.Price
                        && i.ProductVariant.IsActive
                        && i.ProductVariant.Product.IsActive
                        && i.ProductVariant.Product.Category.IsActive
                        && i.SoldCount < i.Quantity);

    private static async Task<Dictionary<int, ActiveFlashSalePrice>> SelectPricesAsync(
        IQueryable<FlashSaleItem> items, Func<int, int> quantityOf, CancellationToken ct)
    {
        var rows = await items
            .Select(i => new
            {
                i.ProductVariantId,
                Price = new ActiveFlashSalePrice(i.FlashSaleId, i.Id, i.SalePrice, i.Quantity - i.SoldCount, i.FlashSale.EndsAt)
            })
            .ToListAsync(ct);

        // API quản trị đã chặn một biến thể nằm trong 2 đợt chồng thời gian; nếu dữ liệu cũ lỡ có thì lấy giá thấp hơn
        var selected = new Dictionary<int, ActiveFlashSalePrice>();
        foreach (var group in rows.GroupBy(row => row.ProductVariantId))
        {
            if (SelectApplicablePrice(group.Select(row => row.Price), quantityOf(group.Key)) is { } price)
            {
                selected.Add(group.Key, price);
            }
        }

        return selected;
    }

    /// <summary>
    /// Giữ suất khi đặt hàng chỉ khi campaign, variant, prices và số suất vẫn khớp quote.
    /// Dùng một câu UPDATE có điều kiện nên 2 người đặt cùng lúc không thể bán vượt Quantity.
    /// Gọi bên trong transaction đặt hàng để hủy theo nếu đặt hàng lỗi.
    /// </summary>
    public static async Task<bool> TryReserveAsync(
        AppDbContext db, int flashSaleItemId, int variantId, int quantity,
        long expectedSalePrice, long expectedOriginalPrice, DateTime utcNow, CancellationToken ct)
    {
        if (quantity <= 0)
        {
            return true;
        }

        var updated = await db.FlashSaleItems
            .Where(i => i.Id == flashSaleItemId
                        && i.ProductVariantId == variantId
                        && i.FlashSale.IsActive
                        && i.FlashSale.StartsAt <= utcNow
                        && i.FlashSale.EndsAt > utcNow
                        && i.SalePrice == expectedSalePrice
                        && i.SalePrice > 0
                        && i.ProductVariant.Price == expectedOriginalPrice
                        && i.SalePrice < i.ProductVariant.Price
                        && i.ProductVariant.IsActive
                        && i.ProductVariant.Product.IsActive
                        && i.ProductVariant.Product.Category.IsActive
                        && i.SoldCount + quantity <= i.Quantity)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.SoldCount, i => i.SoldCount + quantity), ct);
        return updated == 1;
    }

    /// <summary>Trả suất khi hủy đơn: giảm SoldCount, không xuống dưới 0.</summary>
    public static async Task<bool> ReleaseAsync(AppDbContext db, int flashSaleItemId, int quantity, CancellationToken ct)
    {
        if (quantity <= 0)
        {
            return true;
        }

        var released = await db.FlashSaleItems
            .Where(i => i.Id == flashSaleItemId && i.SoldCount >= quantity)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.SoldCount, i => i.SoldCount - quantity), ct);
        return released == 1;
    }

    /// <summary>% giảm so với giá gốc, làm tròn.</summary>
    public static int DiscountPercent(long originalPrice, long salePrice) =>
        originalPrice > 0 && salePrice < originalPrice
            ? (int)Math.Round((originalPrice - salePrice) * 100d / originalPrice)
            : 0;

    /// <summary>
    /// DateTime đọc từ SQL Server không mang múi giờ. Đánh dấu là UTC để JSON trả về có chữ "Z",
    /// front-end đếm ngược đúng giờ.
    /// </summary>
    public static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
