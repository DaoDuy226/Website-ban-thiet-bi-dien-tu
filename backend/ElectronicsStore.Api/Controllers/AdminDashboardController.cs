using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Admin;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Reporting;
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
    private const int MaxDays = 366;

    /// <summary>
    /// Thống kê từ ngày from đến hết ngày to (giờ Việt Nam).
    /// - orderCount: số đơn tạo trong khoảng (theo createdAt).
    /// - paidOrderCount: số đơn đã trả tiền trong khoảng (theo paidAt) và không bị hủy.
    /// - revenue: tổng (totalAmount - shippingFee) của các đơn trong paidOrderCount.
    /// - revenueByDay: mỗi ngày một dòng, kể cả ngày bằng 0.
    /// - topProducts: cộng số lượng bán theo sản phẩm (gộp các biến thể) từ các đơn trong paidOrderCount.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<DashboardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DashboardDto>> Get(
        [FromQuery] DashboardQuery query,
        CancellationToken ct)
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

        if (!ReportingTime.TryGetVietnamDateRangeUtc(
                from,
                to,
                out var startUtc,
                out var endUtc))
        {
            return InvalidField(
                "dateRange",
                "The requested Vietnam date range is outside the supported range.");
        }

        var orderCount = await db.Orders
            .CountAsync(
                o => o.CreatedAt >= startUtc && o.CreatedAt < endUtc,
                ct);

        var paidRevenueInputs = await db.Orders
            .AsNoTracking()
            .RevenueInputs(startUtc, endUtc)
            .ToListAsync(ct);

        var paidRows = paidRevenueInputs
            .Select(row => new
            {
                row.PaidAt,
                Revenue = (decimal)row.TotalAmount - row.ShippingFee
            })
            .ToList();

        var revenueByDay = new List<RevenueByDayDto>();
        long revenue;

        try
        {
            var revenueByDate = paidRows
                .GroupBy(row => ReportingTime.ToVietnamDate(row.PaidAt))
                .ToDictionary(
                    group => group.Key,
                    group => group.Sum(row => row.Revenue));

            if (!ReportingAmount.TryConvertToInt64(
                    paidRows.Sum(row => row.Revenue),
                    out revenue))
            {
                return ReportAmountOverflow();
            }

            for (var day = from; day <= to; day = day.AddDays(1))
            {
                if (!ReportingAmount.TryConvertToInt64(
                        revenueByDate.GetValueOrDefault(day),
                        out var dailyRevenue))
                {
                    return ReportAmountOverflow();
                }

                revenueByDay.Add(
                    new RevenueByDayDto(
                        day.ToString("yyyy-MM-dd"),
                        dailyRevenue));
            }
        }
        catch (OverflowException)
        {
            return ReportAmountOverflow();
        }

        var top = await db.OrderItems
            .Where(i => db.Orders
                .AsNoTracking()
                .EligiblePaidOrders()
                .Where(order =>
                    order.PaidAt >= startUtc &&
                    order.PaidAt < endUtc)
                .Select(order => order.Id)
                .Contains(i.OrderId))
            .GroupBy(i => i.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                QuantitySold = g.Sum(i => i.Quantity)
            })
            .OrderByDescending(x => x.QuantitySold)
            .ThenBy(x => x.ProductId)
            .Take(query.Top)
            .ToListAsync(ct);

        var productIds = top
            .Select(x => x.ProductId)
            .ToList();

        var products = await db.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.ThumbnailUrl
            })
            .ToDictionaryAsync(p => p.Id, ct);

        var topProducts = top
            .Select(x => new TopProductDto(
                x.ProductId,
                products.TryGetValue(x.ProductId, out var p)
                    ? p.Name
                    : string.Empty,
                products.TryGetValue(x.ProductId, out var p2)
                    ? Request.ToAbsoluteUrl(p2.ThumbnailUrl)
                    : null,
                x.QuantitySold))
            .ToList();

        return Ok(new DashboardDto(
            from.ToString("yyyy-MM-dd"),
            to.ToString("yyyy-MM-dd"),
            ReportingTime.IanaVietnamTimeZoneId,
            "VND",
            orderCount,
            paidRows.Count,
            revenue,
            revenueByDay,
            topProducts));
    }

    private static ObjectResult ReportAmountOverflow() =>
        ApiProblem.Create(
            StatusCodes.Status422UnprocessableEntity,
            "REPORT_AMOUNT_OVERFLOW",
            "The requested report amount exceeds the supported integer VND range.");

    private static ObjectResult InvalidField(string field, string message) =>
        ApiProblem.Create(
            StatusCodes.Status400BadRequest,
            "VALIDATION_ERROR",
            message,
            new Dictionary<string, string[]> { [field] = [message] });
}