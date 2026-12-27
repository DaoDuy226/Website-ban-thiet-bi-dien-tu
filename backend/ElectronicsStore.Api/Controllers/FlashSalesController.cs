using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Marketing;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Marketing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Flash sale cho khách xem (khối Flash sale ở trang chủ). Ai cũng xem được.</summary>
[ApiController]
[Route("api/flash-sales")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class FlashSalesController(AppDbContext db) : ControllerBase
{
    private const int MaxUpcoming = 3;

    /// <summary>
    /// Các đợt đang chạy (kèm sản phẩm, giá sale, số suất còn lại, giờ kết thúc) và tối đa 3 đợt sắp diễn ra.
    /// Chỉ gồm biến thể và sản phẩm đang bán. Biến thể hết suất vẫn trả về với Remaining = 0 để hiện "Đã hết".
    /// </summary>
    [HttpGet("active")]
    [ProducesResponseType<ActiveFlashSalesResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ActiveFlashSalesResponse>> GetActive(CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        var running = await LoadAsync(
            db.FlashSales.Where(s => s.IsActive && s.StartsAt <= now && s.EndsAt > now)
                .OrderBy(s => s.EndsAt),
            ct);

        var upcoming = await LoadAsync(
            db.FlashSales.Where(s => s.IsActive && s.StartsAt > now
                                     && s.Items.Any(i => i.ProductVariant.IsActive
                                                         && i.ProductVariant.Product.IsActive
                                                         && i.ProductVariant.Product.Category.IsActive
                                                         && i.SalePrice < i.ProductVariant.Price))
                .OrderBy(s => s.StartsAt)
                .Take(MaxUpcoming),
            ct);

        return Ok(new ActiveFlashSalesResponse(
            FlashSalePricing.AsUtc(now),
            running.Select(ToPublicDto).Where(s => s.Items.Count > 0).ToList(),
            upcoming.Select(ToPublicDto).Where(s => s.Items.Count > 0).ToList()));
    }

    private static Task<List<FlashSale>> LoadAsync(IQueryable<FlashSale> query, CancellationToken ct) =>
        query
            .AsNoTracking()
            .Include(s => s.Items.Where(i => i.ProductVariant.IsActive
                                             && i.ProductVariant.Product.IsActive
                                             && i.ProductVariant.Product.Category.IsActive
                                             && i.SalePrice < i.ProductVariant.Price))
                .ThenInclude(i => i.ProductVariant).ThenInclude(v => v.Product)
            .AsSplitQuery()
            .ToListAsync(ct);

    private PublicFlashSaleDto ToPublicDto(FlashSale sale) => new(
        sale.Id,
        sale.Name,
        FlashSalePricing.AsUtc(sale.StartsAt),
        FlashSalePricing.AsUtc(sale.EndsAt),
        sale.Items
            .Select(i => FlashSaleMapper.ToItemDto(i, Request))
            // Còn suất lên trước, giảm nhiều lên trước
            .OrderByDescending(i => i.Remaining > 0)
            .ThenByDescending(i => i.DiscountPercent)
            .ToList());
}
