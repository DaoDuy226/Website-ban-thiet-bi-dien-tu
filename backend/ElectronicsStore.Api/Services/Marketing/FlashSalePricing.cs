using ElectronicsStore.Api.Data;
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
    /// <summary>
    /// Giá flash sale đang chạy (IsActive, StartsAt ≤ now &lt; EndsAt, còn suất) theo từng biến thể.
    /// Biến thể không có flash sale thì không có trong kết quả.
    /// </summary>
    public static async Task<Dictionary<int, ActiveFlashSalePrice>> LoadActivePricesAsync(
        AppDbContext db, IReadOnlyCollection<int> variantIds, DateTime utcNow, CancellationToken ct)
    {
        if (variantIds.Count == 0)
        {
            return new Dictionary<int, ActiveFlashSalePrice>();
        }

        var ids = variantIds.ToList();
        var rows = await db.FlashSaleItems
            .AsNoTracking()
            .Where(i => ids.Contains(i.ProductVariantId)
                        && i.FlashSale.IsActive
                        && i.FlashSale.StartsAt <= utcNow
                        && i.FlashSale.EndsAt > utcNow
                        && i.SalePrice < i.ProductVariant.Price
                        && i.SoldCount < i.Quantity)
            .Select(i => new
            {
                i.ProductVariantId,
                Price = new ActiveFlashSalePrice(i.FlashSaleId, i.Id, i.SalePrice, i.Quantity - i.SoldCount, i.FlashSale.EndsAt)
            })
            .ToListAsync(ct);

        // API quản trị đã chặn một biến thể nằm trong 2 đợt chồng thời gian; nếu dữ liệu cũ lỡ có thì lấy giá thấp hơn
        return rows
            .GroupBy(r => r.ProductVariantId)
            .ToDictionary(g => g.Key, g => g.Select(r => r.Price).MinBy(p => p.SalePrice)!);
    }

    /// <summary>
    /// Giữ suất khi đặt hàng: tăng SoldCount nếu còn đủ suất. Trả về false nếu đã hết suất.
    /// Dùng một câu UPDATE có điều kiện nên 2 người đặt cùng lúc không thể bán vượt Quantity.
    /// Gọi bên trong transaction đặt hàng để hủy theo nếu đặt hàng lỗi.
    /// </summary>
    public static async Task<bool> TryReserveAsync(AppDbContext db, int flashSaleItemId, int quantity, DateTime utcNow, CancellationToken ct)
    {
        if (quantity <= 0)
        {
            return true;
        }

        var updated = await db.FlashSaleItems
            .Where(i => i.Id == flashSaleItemId
                        && i.FlashSale.IsActive
                        && i.FlashSale.StartsAt <= utcNow
                        && i.FlashSale.EndsAt > utcNow
                        && i.SoldCount + quantity <= i.Quantity)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.SoldCount, i => i.SoldCount + quantity), ct);
        return updated == 1;
    }

    /// <summary>Trả suất khi hủy đơn: giảm SoldCount, không xuống dưới 0.</summary>
    public static async Task ReleaseAsync(AppDbContext db, int flashSaleItemId, int quantity, CancellationToken ct)
    {
        if (quantity <= 0)
        {
            return;
        }

        await db.FlashSaleItems
            .Where(i => i.Id == flashSaleItemId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.SoldCount,
                i => i.SoldCount >= quantity ? i.SoldCount - quantity : 0), ct);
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
