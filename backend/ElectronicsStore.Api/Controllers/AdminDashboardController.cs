using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Admin;
using ElectronicsStore.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Số liệu thống kê cho trang tổng quan admin. Chỉ Admin.</summary>
[ApiController]
[Route("api/admin/dashboard")]
[Authorize(Roles = AppRoles.Admin)]
[Produces("application/json")]
public sealed class AdminDashboardController(AppDbContext db) : ControllerBase
{
    private const string TimeZoneId = "Asia/Ho_Chi_Minh";
    private const int MaxDays = 366;
    private static readonly TimeZoneInfo VietnamTime = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    /// <summary>
    /// Thống kê từ ngày from đến hết ngày to (giờ Việt Nam).
    ///  - orderCount: số đơn tạo trong khoảng (theo createdAt).
    ///  - paidOrderCount: số đơn đã trả tiền trong khoảng (theo paidAt) và không bị hủy.
    ///  - revenue: tổng (totalAmount - shippingFee) của các đơn trong paidOrderCount.
    ///  - revenueByDay: mỗi ngày một dòng, kể cả ngày bằng 0.
    ///  - topProducts: cộng số lượng bán theo sản phẩm (gộp các biến thể) từ các đơn trong paidOrderCount.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<DashboardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DashboardDto>> Get([FromQuery] DashboardQuery query, CancellationToken ct)
    {
        var from = query.From!.Value;
        var to = query.To!.Value;

        if (to < from)
        {
            return InvalidField("to", "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.");
        }
        if (to.DayNumber - from.DayNumber + 1 > MaxDays)
        {
            return InvalidField("to", $"Chỉ xem tối đa {MaxDays} ngày mỗi lần.");
        }

        // Đổi khoảng ngày giờ Việt Nam sang khoảng giờ UTC để so với dữ liệu trong DB
        var startUtc = StartOfDayUtc(from);
        var endUtc = StartOfDayUtc(to.AddDays(1)); // không tính mốc này

        var orderCount = await db.Orders
            .CountAsync(o => o.CreatedAt >= startUtc && o.CreatedAt < endUtc, ct);

        var paidOrders = db.Orders.Where(o =>
            o.PaidAt != null
            && o.PaidAt >= startUtc
            && o.PaidAt < endUtc
            && o.OrderStatus != OrderStatus.Cancelled);

        // Cộng theo ngày ngay trong SQL, không nạp từng đơn. startUtc là 0 giờ Việt Nam (giờ chẵn, không có giờ mùa hè)
        // nên số giờ kể từ startUtc chia 24 là thứ tự ngày trong khoảng.
        var paidByDay = await paidOrders
            .GroupBy(o => EF.Functions.DateDiffHour(startUtc, o.PaidAt!.Value) / 24)
            .Select(g => new { DayIndex = g.Key, OrderCount = g.Count(), Revenue = g.Sum(o => o.TotalAmount - o.ShippingFee) })
            .ToListAsync(ct);
        var revenueByDate = paidByDay.ToDictionary(x => from.AddDays(x.DayIndex), x => x.Revenue);

        var revenueByDay = new List<RevenueByDayDto>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            revenueByDay.Add(new RevenueByDayDto(
                day.ToString("yyyy-MM-dd"),
                revenueByDate.GetValueOrDefault(day)));
        }

        var top = await db.OrderItems
            .Where(i => paidOrders.Select(o => o.Id).Contains(i.OrderId))
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, QuantitySold = g.Sum(i => i.Quantity) })
            .OrderByDescending(x => x.QuantitySold)
            .ThenBy(x => x.ProductId)
            .Take(query.Top)
            .ToListAsync(ct);

        var productIds = top.Select(x => x.ProductId).ToList();
        var products = await db.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.ThumbnailUrl })
            .ToDictionaryAsync(p => p.Id, ct);

        var topProducts = top
            .Select(x => new TopProductDto(
                x.ProductId,
                products.TryGetValue(x.ProductId, out var p) ? p.Name : string.Empty,
                products.TryGetValue(x.ProductId, out var p2) ? Request.ToAbsoluteUrl(p2.ThumbnailUrl) : null,
                x.QuantitySold))
            .ToList();

        return Ok(new DashboardDto(
            from.ToString("yyyy-MM-dd"),
            to.ToString("yyyy-MM-dd"),
            TimeZoneId,
            "VND",
            orderCount,
            paidByDay.Sum(x => x.OrderCount),
            paidByDay.Sum(x => x.Revenue),
            revenueByDay,
            topProducts));
    }

    private static DateTime StartOfDayUtc(DateOnly vietnamDate) =>
        TimeZoneInfo.ConvertTimeToUtc(
            vietnamDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), VietnamTime);

    private static ObjectResult InvalidField(string field, string message) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
            new Dictionary<string, string[]> { [field] = [message] });
}
