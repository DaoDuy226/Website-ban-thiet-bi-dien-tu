using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Coupons;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Reporting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Globalization;
using System.Linq.Expressions;
using System.Text.RegularExpressions;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Admin coupon management and order statistics.</summary>
[ApiController, Route("api/admin/coupons"), Authorize(Roles = AppRoles.AdminOrMarketing), Produces("application/json")]
public sealed class AdminCouponsController(AppDbContext db) : ControllerBase
{
    private static readonly string[] IsoDateTimeFormats =
    [
        "yyyy-MM-dd'T'HH:mm",
        "yyyy-MM-dd'T'HH:mm:ss",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF",
        "yyyy-MM-dd'T'HH:mmzzz",
        "yyyy-MM-dd'T'HH:mm:sszzz",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz",
        "yyyy-MM-dd'T'HH:mm'Z'",
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"
    ];
    private static readonly Regex IsoDateTimeShape = new(
        @"\A\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(?::\d{2}(?:\.\d{1,7})?)?(?:Z|[+-]\d{2}:\d{2})?\z",
        RegexOptions.CultureInvariant);

    [HttpGet]
    [ProducesResponseType<AdminCouponPageDto>(200)]
    public async Task<ActionResult<AdminCouponPageDto>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? search = null, [FromQuery] bool? isActive = null, [FromQuery] string? validity = null, CancellationToken ct = default)
    {
        if (page < 1 || pageSize is < 1 or > 100) return Invalid("page", "page must be >= 1 and pageSize must be between 1 and 100.");
        if (!AdminPaginationOffset.TryGetSkipOffset(page, pageSize, out var offset))
            return Invalid("page", "Pagination offset exceeds the supported range.");
        var now = DateTime.UtcNow;
        var q = db.Coupons.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search)) { var term = search.Trim().ToUpperInvariant(); q = q.Where(c => c.Code.ToUpper().Contains(term)); }
        if (isActive.HasValue) q = q.Where(c => c.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(validity))
        {
            var predicate = GetValidityPredicate(validity.Trim().ToLowerInvariant(), now);
            if (predicate is null) return Invalid("validity", "Use upcoming, active, or expired.");
            q = q.Where(predicate);
        }
        var count = await q.CountAsync(ct);
        var coupons = await q.OrderBy(c => c.Id).Skip(offset).Take(pageSize).ToListAsync(ct);
        var items = coupons.Select(ToDto).ToList();
        return Ok(new AdminCouponPageDto(items, page, pageSize, count));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<AdminCouponDto>(200)]
    public async Task<ActionResult<AdminCouponDto>> Get(int id, CancellationToken ct)
    {
        var coupon = await db.Coupons.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        return coupon is null ? Missing() : Ok(ToDto(coupon));
    }

    [HttpPost]
    [ProducesResponseType<AdminCouponDto>(201)]
    public async Task<ActionResult<AdminCouponDto>> Create(AdminCouponRequest? request, CancellationToken ct)
    {
        if (request is null) return Invalid("request", "Request is required.");
        var error = Validate(request); if (error is not null) return error;
        var code = Normalize(request.Code!);
        if (await db.Coupons.AnyAsync(c => c.Code == code, ct)) return ConflictCode();
        var coupon = new Coupon(); Apply(coupon, request, code); db.Coupons.Add(coupon);
        try { await db.SaveChangesAsync(ct); } catch (DbUpdateException ex) when (IsUnique(ex)) { return ConflictCode(); }
        return CreatedAtAction(nameof(Get), new { id = coupon.Id }, ToDto(coupon));
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<AdminCouponDto>(200)]
    public async Task<ActionResult<AdminCouponDto>> Update(int id, AdminCouponRequest? request, CancellationToken ct)
    {
        if (request is null) return Invalid("request", "Request is required.");
        if (!await db.Coupons.AsNoTracking().AnyAsync(c => c.Id == id, ct)) return Missing();
        var error = Validate(request); if (error is not null) return error;
        var code = Normalize(request.Code!);
        if (await db.Coupons.AnyAsync(c => c.Id != id && c.Code == code, ct)) return ConflictCode();

        var update = db.Coupons.Where(c => c.Id == id);
        if (request.UsageLimit is int newUsageLimit)
        {
            update = update.Where(c => c.UsedCount <= newUsageLimit);
        }

        try
        {
            var changed = await update.ExecuteUpdateAsync(setters => setters
                .SetProperty(c => c.Code, code)
                .SetProperty(c => c.Description, string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim())
                .SetProperty(c => c.DiscountType, request.DiscountType!.Value)
                .SetProperty(c => c.DiscountValue, request.DiscountValue!.Value)
                .SetProperty(c => c.MaxDiscountAmount, request.MaxDiscountAmount)
                .SetProperty(c => c.MinOrderAmount, request.MinOrderAmount!.Value)
                .SetProperty(c => c.StartsAt, Utc(request.StartsAt!.Value))
                .SetProperty(c => c.EndsAt, Utc(request.EndsAt!.Value))
                .SetProperty(c => c.UsageLimit, request.UsageLimit)
                .SetProperty(c => c.IsActive, request.IsActive!.Value), ct);

            if (changed == 0)
            {
                if (!await db.Coupons.AsNoTracking().AnyAsync(c => c.Id == id, ct)) return Missing();
                return ApiProblem.Create(StatusCodes.Status409Conflict, "COUPON_USAGE_LIMIT_CONFLICT",
                    "UsageLimit cannot be lower than the current UsedCount.");
            }
        }
        catch (DbUpdateException ex) when (IsUnique(ex))
        {
            return ConflictCode();
        }
        catch (SqlException ex) when (IsUnique(ex))
        {
            return ConflictCode();
        }

        var updated = ToDto(await db.Coupons.AsNoTracking().SingleAsync(c => c.Id == id, ct));
        return Ok(updated);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, AdminCouponStatusRequest? request, CancellationToken ct)
    {
        if (request is null) return Invalid("request", "Request is required.");
        if (request.IsActive is null) return Invalid("isActive", "Please provide isActive as true or false.");
        var changed = await db.Coupons.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsActive, request.IsActive.Value), ct);
        return changed == 0 ? Missing() : NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var coupon = await db.Coupons.Where(c => c.Id == id).Select(c => new { c.Id, c.UsedCount }).FirstOrDefaultAsync(ct);
        if (coupon is null) return Missing();
        if (coupon.UsedCount > 0 || await db.Orders.AnyAsync(o => o.CouponId == id, ct)) return ApiProblem.Create(409, "COUPON_IN_USE", "Coupon referenced by an order cannot be deleted.");
        try
        {
            var deleted = await db.Coupons.Where(c => c.Id == id).ExecuteDeleteAsync(ct);
            if (deleted == 0) return Missing();
            await transaction.CommitAsync(ct);
            return NoContent();
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return ApiProblem.Create(409, "COUPON_IN_USE", "Coupon referenced by an order cannot be deleted.");
        }
    }

    [HttpGet("statistics")]
    public Task<ActionResult<AdminCouponStatisticsDto>> AllStatistics([FromQuery] string? from, [FromQuery] string? to, CancellationToken ct) => Statistics(null, from, to, ct);

    /// <summary>
    /// Returns Coupon and Flash Sale statistics from historical non-cancelled orders. Date-only values use Vietnam calendar days; revenue is attributed by PaidAt.
    /// </summary>
    [HttpGet("/api/admin/promotions/stats")]
    [ProducesResponseType<AdminPromotionStatsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminPromotionStatsDto>> PromotionStatistics(
        [FromQuery] string? from,
        [FromQuery] string? to,
        CancellationToken ct)
    {
        if (!TryParsePromotionStatsRange(from, false, out var fromUtc) || !TryParsePromotionStatsRange(to, true, out var toExclusiveUtc))
        {
            return Invalid("dateRange", "Use ISO dates (yyyy-MM-dd) or ISO date-times. Date-only values use Vietnam time, with to including that local calendar day. Date-times without an offset are interpreted as UTC.");
        }
        if (HasInvalidPromotionRange(fromUtc, toExclusiveUtc))
        {
            return Invalid("from", "from must not be after to.");
        }

        var couponOrders = db.Orders.AsNoTracking()
            .Where(order => order.CouponId != null && order.OrderStatus != OrderStatus.Cancelled);
        if (fromUtc.HasValue) couponOrders = couponOrders.Where(order => order.CreatedAt >= fromUtc.Value);
        if (toExclusiveUtc.HasValue) couponOrders = couponOrders.Where(order => order.CreatedAt < toExclusiveUtc.Value);
        var couponOrderAggregates = await couponOrders
            .GroupBy(o => o.CouponId!.Value)
            .Select(group => new
            {
                CouponId = group.Key,
                OrderCount = group.Count(),
                TotalDiscount = group.Sum(order => (decimal)order.DiscountAmount)
            })
            .ToListAsync(ct);

        var paidCouponOrders = db.Orders.AsNoTracking()
            .Where(order => order.CouponId != null)
            .EligiblePaidOrders();
        if (fromUtc.HasValue) paidCouponOrders = paidCouponOrders.Where(order => order.PaidAt >= fromUtc.Value);
        if (toExclusiveUtc.HasValue) paidCouponOrders = paidCouponOrders.Where(order => order.PaidAt < toExclusiveUtc.Value);
        var couponRevenueRows = await paidCouponOrders
            .Select(order => new
            {
                CouponId = order.CouponId!.Value,
                order.TotalAmount,
                order.ShippingFee
            })
            .ToListAsync(ct);
        var couponRevenueAggregates = couponRevenueRows
            .GroupBy(row => row.CouponId)
            .Select(group => new
            {
                CouponId = group.Key,
                Revenue = group.Sum(row => (decimal)row.TotalAmount - row.ShippingFee)
            })
            .ToList();

        var couponIds = couponOrderAggregates.Select(row => row.CouponId)
            .Union(couponRevenueAggregates.Select(row => row.CouponId))
            .ToArray();
        var couponCodes = await db.Coupons.AsNoTracking()
            .Where(coupon => couponIds.Contains(coupon.Id))
            .ToDictionaryAsync(coupon => coupon.Id, coupon => coupon.Code, ct);
        var orderTotals = couponOrderAggregates.ToDictionary(row => row.CouponId);
        var revenues = couponRevenueAggregates.ToDictionary(row => row.CouponId, row => row.Revenue);
        var coupons = new List<AdminPromotionCouponStatsDto>(couponCodes.Count);
        foreach (var (couponId, code) in couponCodes.OrderBy(pair => pair.Value))
        {
            var totalDiscount = orderTotals.TryGetValue(couponId, out var orderTotal)
                ? orderTotal.TotalDiscount
                : 0m;
            var revenue = revenues.GetValueOrDefault(couponId);
            if (!ReportingAmount.TryConvertToInt64(totalDiscount, out var discountAmount)
                || !ReportingAmount.TryConvertToInt64(revenue, out var revenueAmount))
                return ReportAmountOverflow();

            coupons.Add(new AdminPromotionCouponStatsDto(
                code,
                orderTotal?.OrderCount ?? 0,
                discountAmount,
                revenueAmount));
        }

        var flashSaleItems = db.OrderItems.AsNoTracking()
            .Where(i => i.FlashSaleItemId != null && i.Order.OrderStatus != OrderStatus.Cancelled);
        if (fromUtc.HasValue) flashSaleItems = flashSaleItems.Where(i => i.Order.CreatedAt >= fromUtc.Value);
        if (toExclusiveUtc.HasValue) flashSaleItems = flashSaleItems.Where(i => i.Order.CreatedAt < toExclusiveUtc.Value);

        var flashSaleQuantities = await flashSaleItems
            .GroupBy(i => new { i.FlashSaleItem!.FlashSaleId, i.FlashSaleItem.FlashSale.Name })
            .Select(g => new
            {
                g.Key.FlashSaleId,
                g.Key.Name,
                QuantitySold = g.Sum(item => (decimal)item.Quantity)
            })
            .ToListAsync(ct);

        var paidOrderIds = db.Orders.AsNoTracking()
            .EligiblePaidOrders();
        if (fromUtc.HasValue) paidOrderIds = paidOrderIds.Where(order => order.PaidAt >= fromUtc.Value);
        if (toExclusiveUtc.HasValue) paidOrderIds = paidOrderIds.Where(order => order.PaidAt < toExclusiveUtc.Value);
        var flashSaleRevenueRows = await db.OrderItems.AsNoTracking()
            .Where(item => item.FlashSaleItemId != null && paidOrderIds.Select(order => order.Id).Contains(item.OrderId))
            .Select(item => new
            {
                FlashSaleId = item.FlashSaleItem!.FlashSaleId,
                Name = item.FlashSaleItem.FlashSale.Name,
                item.LineTotal
            })
            .ToListAsync(ct);
        var flashSaleRevenues = flashSaleRevenueRows
            .GroupBy(item => new { item.FlashSaleId, item.Name })
            .Select(group => new
            {
                group.Key.FlashSaleId,
                group.Key.Name,
                Revenue = group.Sum(item => (decimal)item.LineTotal)
            })
            .ToList();

        var quantityBySale = flashSaleQuantities.ToDictionary(row => row.FlashSaleId);
        var revenueBySale = flashSaleRevenues.ToDictionary(row => row.FlashSaleId, row => row.Revenue);
        var flashSaleIds = quantityBySale.Keys.Union(revenueBySale.Keys);
        var flashSales = new List<AdminPromotionFlashSaleStatsDto>();
        foreach (var flashSaleId in flashSaleIds)
        {
            quantityBySale.TryGetValue(flashSaleId, out var quantity);
            var revenue = revenueBySale.GetValueOrDefault(flashSaleId);
            var quantitySold = quantity?.QuantitySold ?? 0m;
            if (quantitySold < int.MinValue || quantitySold > int.MaxValue)
                return ReportQuantityOverflow();
            if (!ReportingAmount.TryConvertToInt64(revenue, out var revenueAmount))
                return ReportAmountOverflow();

            flashSales.Add(new AdminPromotionFlashSaleStatsDto(
                flashSaleId,
                quantity?.Name ?? flashSaleRevenues.Single(row => row.FlashSaleId == flashSaleId).Name,
                decimal.ToInt32(quantitySold),
                revenueAmount));
        }
        flashSales = flashSales.OrderBy(row => row.Name).ToList();

        return Ok(new AdminPromotionStatsDto(coupons, flashSales));
    }

    [HttpGet("{id:int}/statistics")]
    public async Task<ActionResult<AdminCouponStatisticsDto>> OneStatistics(int id, [FromQuery] string? from, [FromQuery] string? to, CancellationToken ct) => await db.Coupons.AsNoTracking().AnyAsync(c => c.Id == id, ct) ? await Statistics(id, from, to, ct) : Missing();

    private async Task<ActionResult<AdminCouponStatisticsDto>> Statistics(int? id, string? from, string? to, CancellationToken ct)
    {
        if (!TryParseRange(from, false, out var fromUtc) || !TryParseRange(to, true, out var toExclusiveUtc)) return Invalid("dateRange", "Use ISO dates (yyyy-MM-dd) or ISO date-times. Date-times without an offset are interpreted as UTC; date-only to includes that day.");
        if (HasInvalidRange(from, fromUtc, to, toExclusiveUtc)) return Invalid("from", "from must not be after to.");
        var q = db.Orders.AsNoTracking().AsQueryable(); if (id.HasValue) q = q.Where(o => o.CouponId == id); else q = q.Where(o => o.CouponId != null);
        if (fromUtc.HasValue) q = q.Where(o => o.CreatedAt >= fromUtc.Value); if (toExclusiveUtc.HasValue) q = q.Where(o => o.CreatedAt < toExclusiveUtc.Value);
        var x = await q.GroupBy(_ => 1).Select(g => new
        {
            Count = g.Count(),
            Discount = g.Sum(o => (decimal)o.DiscountAmount),
            Subtotal = g.Sum(o => (decimal)o.Subtotal),
            Net = g.Sum(o => (decimal)o.TotalAmount),
            PaidCount = g.Count(o => o.PaymentStatus == PaymentStatus.Paid && o.OrderStatus != OrderStatus.Cancelled),
            Revenue = g.Sum(o => o.PaymentStatus == PaymentStatus.Paid && o.OrderStatus != OrderStatus.Cancelled ? (decimal)o.TotalAmount : 0m),
            Unpaid = g.Count(o => o.PaymentStatus == PaymentStatus.Unpaid && o.OrderStatus != OrderStatus.Cancelled),
            Cancelled = g.Count(o => o.OrderStatus == OrderStatus.Cancelled)
        }).FirstOrDefaultAsync(ct);

        if (x is null)
            return Ok(new AdminCouponStatisticsDto(0, 0, 0, 0, 0, 0, 0, 0));

        if (!ReportingAmount.TryConvertToInt64(x.Discount, out var discount)
            || !ReportingAmount.TryConvertToInt64(x.Subtotal, out var subtotal)
            || !ReportingAmount.TryConvertToInt64(x.Net, out var net)
            || !ReportingAmount.TryConvertToInt64(x.Revenue, out var revenue))
            return ReportAmountOverflow();

        return Ok(new AdminCouponStatisticsDto(x.Count, discount, subtotal, net, x.PaidCount, revenue, x.Unpaid, x.Cancelled));
    }

    internal static ObjectResult? Validate(AdminCouponRequest r)
    {
        var missing = new Dictionary<string, string[]>();
        void Require(string field, object? value, string label)
        {
            if (value is null) missing[field] = [$"Thiếu {label}."];
        }
        Require("discountType", r.DiscountType, "loại giảm giá");
        Require("discountValue", r.DiscountValue, "giá trị giảm");
        Require("minOrderAmount", r.MinOrderAmount, "giá trị đơn tối thiểu");
        Require("startsAt", r.StartsAt, "thời gian bắt đầu");
        Require("endsAt", r.EndsAt, "thời gian kết thúc");
        Require("isActive", r.IsActive, "trạng thái bật/tắt");
        if (missing.Count > 0) return ApiProblem.Create(400, "VALIDATION_ERROR", string.Join(" ", missing.Values.Select(m => m[0])), missing);

        if (string.IsNullOrWhiteSpace(r.Code) || Normalize(r.Code).Length > 50) return Invalid("code", "Code is required and must not exceed 50 characters.");
        if (r.Description?.Length > 300) return Invalid("description", "Description must not exceed 300 characters.");
        if (!Enum.IsDefined(r.DiscountType!.Value)) return Invalid("discountType", "DiscountType is invalid.");
        if (r.DiscountType == DiscountType.FixedAmount && r.DiscountValue <= 0 || r.DiscountType == DiscountType.Percent && r.DiscountValue is < 1 or > 100) return Invalid("discountValue", "DiscountValue is invalid for the discount type.");
        if (r.MaxDiscountAmount is <= 0 || r.MinOrderAmount < 0 || r.UsageLimit is <= 0) return Invalid("amount", "Amount and usage limits are invalid.");
        if (Utc(r.StartsAt!.Value) >= Utc(r.EndsAt!.Value)) return Invalid("endsAt", "StartsAt must be earlier than EndsAt."); return null;
    }
    private static void Apply(Coupon c, AdminCouponRequest r, string code) { c.Code = code; c.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim(); c.DiscountType = r.DiscountType!.Value; c.DiscountValue = r.DiscountValue!.Value; c.MaxDiscountAmount = r.MaxDiscountAmount; c.MinOrderAmount = r.MinOrderAmount!.Value; c.StartsAt = Utc(r.StartsAt!.Value); c.EndsAt = Utc(r.EndsAt!.Value); c.UsageLimit = r.UsageLimit; c.IsActive = r.IsActive!.Value; }
    private static string Normalize(string value) => value.Trim().ToUpperInvariant();
    private static Expression<Func<Coupon, bool>>? GetValidityPredicate(string validity, DateTime now) => validity switch
    {
        "upcoming" => coupon => coupon.StartsAt > now,
        "active" => coupon => coupon.StartsAt <= now && coupon.EndsAt > now,
        "expired" => coupon => coupon.EndsAt <= now,
        _ => null
    };
    private static DateTime Utc(DateTime value) => value.Kind switch { DateTimeKind.Utc => value, DateTimeKind.Local => value.ToUniversalTime(), _ => DateTime.SpecifyKind(value, DateTimeKind.Utc) };
    private static bool TryParsePromotionStatsRange(string? value, bool isUpper, out DateTime? utc)
    {
        utc = null;
        if (value is null) return true;

        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            if (isUpper && date == DateOnly.MaxValue)
                return false;
            var boundaryDate = isUpper ? date.AddDays(1) : date;
            if (!ReportingTime.TryGetVietnamDateBoundaryUtc(boundaryDate, out var boundaryUtc))
                return false;
            utc = boundaryUtc;
            return true;
        }

        if (IsoDateTimeShape.IsMatch(value)
            && DateTimeOffset.TryParseExact(
                value,
                IsoDateTimeFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var offset))
        {
            utc = offset.UtcDateTime;
            return true;
        }

        return false;
    }
    private static bool TryParseRange(string? value, bool isUpper, out DateTime? utc)
    {
        utc = null;
        if (value is null) return true;
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            if (isUpper && date == DateOnly.MaxValue) return false;
            var boundary = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            utc = isUpper ? boundary.AddDays(1) : boundary;
            return true;
        }
        if (IsoDateTimeShape.IsMatch(value)
            && DateTimeOffset.TryParseExact(
                value,
                IsoDateTimeFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var offset))
        {
            utc = offset.UtcDateTime;
            return true;
        }
        return false;
    }
    private static bool HasInvalidRange(string? from, DateTime? fromUtc, string? to, DateTime? toExclusiveUtc)
    {
        if (!fromUtc.HasValue || !toExclusiveUtc.HasValue) return false;
        var toIsDateOnly = to is not null
            && DateOnly.TryParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
        return toIsDateOnly
            ? fromUtc.Value >= toExclusiveUtc.Value
            : fromUtc.Value > toExclusiveUtc.Value;
    }
    private static bool HasInvalidPromotionRange(DateTime? fromUtc, DateTime? toExclusiveUtc) =>
        fromUtc.HasValue && toExclusiveUtc.HasValue && fromUtc.Value >= toExclusiveUtc.Value;
    private static AdminCouponDto ToDto(Coupon c) => new(c.Id, c.Code, c.Description, c.DiscountType, c.DiscountValue, c.MaxDiscountAmount, c.MinOrderAmount, Utc(c.StartsAt), Utc(c.EndsAt), c.UsageLimit, c.UsedCount, c.IsActive);
    private static ObjectResult ReportAmountOverflow() => ApiProblem.Create(422, "REPORT_AMOUNT_OVERFLOW", "The requested report amount exceeds the supported integer VND range.");
    private static ObjectResult ReportQuantityOverflow() => ApiProblem.Create(422, "REPORT_QUANTITY_OVERFLOW", "The requested Flash Sale quantity exceeds the supported integer range.");
    private static bool IsUnique(DbUpdateException ex) => ex.InnerException is SqlException sql && sql.Number is 2601 or 2627;
    private static bool IsUnique(SqlException ex) => ex.Number is 2601 or 2627;
    private static ObjectResult ConflictCode() => ApiProblem.Create(409, "COUPON_CODE_TAKEN", "Coupon code is already in use.");
    private static ObjectResult Missing() => ApiProblem.Create(404, "COUPON_NOT_FOUND", "Coupon not found.");
    private static ObjectResult Invalid(string field, string message) => ApiProblem.Create(400, "VALIDATION_ERROR", message, new Dictionary<string, string[]> { [field] = [message] });
}
