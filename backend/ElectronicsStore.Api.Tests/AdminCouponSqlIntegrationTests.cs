using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Coupons;
using ElectronicsStore.Api.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[Collection(CouponSqlServerCollection.Name)]
public sealed class AdminCouponSqlIntegrationTests
{
    [CouponSqlServerFact]
    public async Task ListSupportsSearchStatusValidityAndPagination()
    {
        await using var scope = await OpenTestDatabaseAsync();
        var now = DateTime.UtcNow;
        var prefix = NewCodePrefix();
        var coupons = new[]
        {
            NewCoupon(prefix + "-A", now.AddDays(-2), now.AddDays(2), isActive: true),
            NewCoupon(prefix + "-B", now.AddDays(-1), now.AddDays(2), isActive: true),
            NewCoupon(prefix + "-C", now.AddDays(-2), now.AddDays(2), isActive: false),
            NewCoupon(prefix + "-D", now.AddDays(2), now.AddDays(3), isActive: true),
            NewCoupon(prefix + "-E", now.AddDays(-3), now.AddDays(-1), isActive: true)
        };
        scope.Db.Coupons.AddRange(coupons);
        await scope.Db.SaveChangesAsync();

        var controller = new AdminCouponsController(scope.Db);
        var first = await controller.List(1, 2, prefix, null, null, CancellationToken.None);
        var second = await controller.List(2, 2, prefix, null, null, CancellationToken.None);
        var third = await controller.List(3, 2, prefix, null, null, CancellationToken.None);
        var activeFlag = await controller.List(1, 20, prefix, true, null, CancellationToken.None);
        var inactiveFlag = await controller.List(1, 20, prefix, false, null, CancellationToken.None);
        var activeValidity = await controller.List(1, 20, prefix, null, "active", CancellationToken.None);
        var upcomingValidity = await controller.List(1, 20, prefix, null, "upcoming", CancellationToken.None);
        var expiredValidity = await controller.List(1, 20, prefix, null, "expired", CancellationToken.None);

        Assert.Equal(5, Page(first).TotalCount);
        Assert.Collection(Page(first).Items, _ => { }, _ => { });
        Assert.Collection(Page(second).Items, _ => { }, _ => { });
        Assert.Single(Page(third).Items);
        Assert.Equal(5, Page(first).Items.Concat(Page(second).Items).Concat(Page(third).Items).Select(x => x.Id).Distinct().Count());
        Assert.Equal(4, Page(activeFlag).TotalCount);
        Assert.Equal(1, Page(inactiveFlag).TotalCount);
        Assert.Equal(3, Page(activeValidity).TotalCount);
        Assert.Equal(prefix + "-C", Assert.Single(Page(activeValidity).Items, x => x.Code.EndsWith("-C", StringComparison.Ordinal)).Code);
        Assert.Equal(prefix + "-D", Assert.Single(Page(upcomingValidity).Items).Code);
        Assert.Equal(prefix + "-E", Assert.Single(Page(expiredValidity).Items).Code);
    }

    [CouponSqlServerFact]
    public async Task GetByIdReturnsDtoForExistingCouponAnd404ForMissingCoupon()
    {
        await using var scope = await OpenTestDatabaseAsync();
        var coupon = NewCoupon(NewCodePrefix(), DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(1));
        scope.Db.Coupons.Add(coupon);
        await scope.Db.SaveChangesAsync();
        var controller = new AdminCouponsController(scope.Db);

        var existing = await controller.Get(coupon.Id, CancellationToken.None);
        var missing = await controller.Get(int.MaxValue, CancellationToken.None);

        var found = Assert.IsType<OkObjectResult>(existing.Result);
        var dto = Assert.IsType<AdminCouponDto>(found.Value);
        Assert.Equal(coupon.Code, dto.Code);
        Assert.Equal(coupon.DiscountType, dto.DiscountType);
        var notFound = Assert.IsType<ObjectResult>(missing.Result);
        Assert.Equal(StatusCodes.Status404NotFound, notFound.StatusCode);
    }

    [CouponSqlServerFact]
    public async Task CreateAcceptsFixedAndPercentCouponsAndRejectsNormalizedDuplicateCode()
    {
        await using var scope = await OpenTestDatabaseAsync();
        var now = DateTime.UtcNow;
        var controller = new AdminCouponsController(scope.Db);
        var code = NewCodePrefix();
        var fixedRequest = Request(code.ToLowerInvariant(), DiscountType.FixedAmount, 100);
        var percentRequest = Request(code + "-PCT", DiscountType.Percent, 15);

        var createdFixed = await controller.Create(fixedRequest, CancellationToken.None);
        var createdPercent = await controller.Create(percentRequest, CancellationToken.None);
        var duplicate = await controller.Create(Request($"  {code.ToLowerInvariant()}  ", DiscountType.FixedAmount, 200), CancellationToken.None);

        Assert.Equal(StatusCodes.Status201Created, Assert.IsType<CreatedAtActionResult>(createdFixed.Result).StatusCode);
        Assert.Equal(code, Assert.IsType<AdminCouponDto>(Assert.IsType<CreatedAtActionResult>(createdFixed.Result).Value).Code);
        Assert.Equal(DiscountType.Percent, Assert.IsType<AdminCouponDto>(Assert.IsType<CreatedAtActionResult>(createdPercent.Result).Value).DiscountType);
        var conflict = Assert.IsType<ObjectResult>(duplicate.Result);
        Assert.Equal(StatusCodes.Status409Conflict, conflict.StatusCode);
        Assert.Equal("COUPON_CODE_TAKEN", Assert.IsAssignableFrom<ProblemDetails>(conflict.Value).Extensions["code"]);
        Assert.True(now < fixedRequest.EndsAt);
    }

    [CouponSqlServerFact]
    public async Task DeleteAllowsUnusedCouponAndRejectsUsedOrOrderReferencedCoupon()
    {
        var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        var options = TestOptions(guard);
        var unused = NewCoupon(NewCodePrefix(), DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(1));
        var used = NewCoupon(NewCodePrefix(), DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(1));
        used.UsedCount = 1;
        var referenced = NewCoupon(NewCodePrefix(), DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(1));
        var user = NewUser();
        var couponIds = new[] { unused, used, referenced };
        try
        {
            await using (var setup = new AppDbContext(options))
            {
                setup.Coupons.AddRange(couponIds);
                setup.Users.Add(user);
                await setup.SaveChangesAsync();
                setup.Orders.Add(NewOrder(user.Id, referenced.Id));
                await setup.SaveChangesAsync();
            }

            IActionResult unusedResult;
            IActionResult usedResult;
            IActionResult referencedResult;
            await using (var actions = new AppDbContext(options))
            {
                var controller = new AdminCouponsController(actions);
                unusedResult = await controller.Delete(unused.Id, CancellationToken.None);
                usedResult = await controller.Delete(used.Id, CancellationToken.None);
                referencedResult = await controller.Delete(referenced.Id, CancellationToken.None);
            }

            Assert.IsType<NoContentResult>(unusedResult);
            AssertConflictCode(usedResult, "COUPON_IN_USE");
            AssertConflictCode(referencedResult, "COUPON_IN_USE");
            await using var verify = new AppDbContext(options);
            Assert.True(await verify.Orders.AsNoTracking().AnyAsync(o => o.UserId == user.Id && o.CouponId == referenced.Id));
            Assert.True(await verify.Coupons.AsNoTracking().AnyAsync(c => c.Id == used.Id));
            Assert.True(await verify.Coupons.AsNoTracking().AnyAsync(c => c.Id == referenced.Id));
        }
        finally
        {
            await using var cleanup = new AppDbContext(options);
            await using var transaction = await cleanup.Database.BeginTransactionAsync();
            await cleanup.Orders.Where(o => o.UserId == user.Id).ExecuteDeleteAsync();
            await cleanup.Coupons.Where(c => couponIds.Select(x => x.Id).Contains(c.Id)).ExecuteDeleteAsync();
            await cleanup.Users.Where(u => u.Id == user.Id).ExecuteDeleteAsync();
            await transaction.CommitAsync();
        }
    }

    [CouponSqlServerFact]
    public async Task CouponStatisticsAggregateOrdersAndRevenueByPaymentAndOrderStatusWithinDateRange()
    {
        await using var scope = await OpenTestDatabaseAsync();
        var coupon = NewCoupon(NewCodePrefix(), DateTime.UtcNow.AddDays(-2), DateTime.UtcNow.AddDays(2));
        var user = NewUser();
        scope.Db.Coupons.Add(coupon);
        scope.Db.Users.Add(user);
        await scope.Db.SaveChangesAsync();
        var day = new DateTime(2041, 5, 6, 0, 0, 0, DateTimeKind.Utc);
        scope.Db.Orders.AddRange(
            NewOrder(user.Id, coupon.Id, day.AddHours(8), OrderStatus.Delivered, PaymentStatus.Paid, 800, 100),
            NewOrder(user.Id, coupon.Id, day.AddHours(9), OrderStatus.PendingConfirmation, PaymentStatus.Unpaid, 900, 50),
            NewOrder(user.Id, coupon.Id, day.AddHours(10), OrderStatus.Cancelled, PaymentStatus.Paid, 700, 70),
            NewOrder(user.Id, coupon.Id, day.AddHours(11), OrderStatus.Cancelled, PaymentStatus.Unpaid, 600, 60),
            NewOrder(user.Id, coupon.Id, day.AddDays(1), OrderStatus.Delivered, PaymentStatus.Paid, 500, 500));
        await scope.Db.SaveChangesAsync();
        var result = await new AdminCouponsController(scope.Db)
            .OneStatistics(coupon.Id, "2041-05-06", "2041-05-06", CancellationToken.None);

        var stats = Assert.IsType<AdminCouponStatisticsDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(4, stats.OrderCount);
        Assert.Equal(280, stats.TotalDiscountAmount);
        Assert.Equal(1, stats.PaidOrderCount);
        Assert.Equal(800, stats.PaidRevenue);
        Assert.Equal(1, stats.UnpaidOrderCount);
        Assert.Equal(2, stats.CancelledOrderCount);
    }

    [CouponSqlServerFact]
    public async Task PromotionStatisticsReturnsCouponAggregateForRequestedDateAndEmptyResultsWhenNoOrdersMatch()
    {
        await using var scope = await OpenTestDatabaseAsync();
        var coupon = NewCoupon(NewCodePrefix(), DateTime.UtcNow.AddDays(-2), DateTime.UtcNow.AddDays(2));
        var user = NewUser();
        scope.Db.Coupons.Add(coupon);
        scope.Db.Users.Add(user);
        await scope.Db.SaveChangesAsync();
        var day = new DateTime(2042, 6, 7, 0, 0, 0, DateTimeKind.Utc);
        scope.Db.Orders.AddRange(
            NewOrder(user.Id, coupon.Id, day.AddHours(8), OrderStatus.Delivered, PaymentStatus.Paid, 1200, 100),
            NewOrder(user.Id, coupon.Id, day.AddHours(9), OrderStatus.Cancelled, PaymentStatus.Paid, 700, 80),
            NewOrder(user.Id, coupon.Id, day.AddDays(1), OrderStatus.Delivered, PaymentStatus.Paid, 600, 600));
        await scope.Db.SaveChangesAsync();
        var controller = new AdminCouponsController(scope.Db);

        var inRange = await controller.PromotionStatistics("2042-06-07", "2042-06-07", CancellationToken.None);
        var noMatch = await controller.PromotionStatistics("2042-06-09", "2042-06-09", CancellationToken.None);

        var response = Assert.IsType<AdminPromotionStatsDto>(Assert.IsType<OkObjectResult>(inRange.Result).Value);
        var couponStats = Assert.Single(response.Coupons);
        Assert.Equal(coupon.Code, couponStats.Code);
        Assert.Equal(1, couponStats.OrderCount);
        Assert.Equal(100, couponStats.TotalDiscount);
        Assert.Equal(1200, couponStats.Revenue);
        Assert.Empty(response.FlashSales);
        var emptyResponse = Assert.IsType<AdminPromotionStatsDto>(Assert.IsType<OkObjectResult>(noMatch.Result).Value);
        Assert.Empty(emptyResponse.Coupons);
        Assert.Empty(emptyResponse.FlashSales);
    }

    private static AdminCouponPageDto Page(ActionResult<AdminCouponPageDto> result) =>
        Assert.IsType<AdminCouponPageDto>(Assert.IsType<OkObjectResult>(result.Result).Value);

    private static Coupon NewCoupon(string code, DateTime startsAt, DateTime endsAt, bool isActive = true) => new()
    {
        Code = code,
        DiscountType = DiscountType.FixedAmount,
        DiscountValue = 100,
        MinOrderAmount = 0,
        StartsAt = startsAt,
        EndsAt = endsAt,
        UsageLimit = 100,
        UsedCount = 0,
        IsActive = isActive
    };

    private static AdminCouponRequest Request(string code, DiscountType discountType, long discountValue) => new(
        code,
        "SQL integration coupon",
        discountType,
        discountValue,
        null,
        0,
        DateTime.UtcNow.AddDays(-1),
        DateTime.UtcNow.AddDays(1),
        20,
        true);

    private static AppUser NewUser()
    {
        var suffix = Guid.NewGuid().ToString("N");
        return new AppUser
        {
            Id = suffix,
            UserName = $"coupon-test-{suffix}",
            NormalizedUserName = $"COUPON-TEST-{suffix}",
            FullName = "Coupon SQL test"
        };
    }

    private static Order NewOrder(
        string userId,
        int couponId,
        DateTime? createdAt = null,
        OrderStatus orderStatus = OrderStatus.Delivered,
        PaymentStatus paymentStatus = PaymentStatus.Paid,
        long totalAmount = 1000,
        long discountAmount = 100) => new()
    {
        OrderNumber = $"CT-{Guid.NewGuid():N}"[..20],
        UserId = userId,
        RecipientName = "Coupon SQL test",
        Phone = "0900000000",
        AddressLine = "Test address",
        PaymentMethod = PaymentMethod.Cod,
        OrderStatus = orderStatus,
        PaymentStatus = paymentStatus,
        Subtotal = totalAmount + discountAmount,
        DiscountAmount = discountAmount,
        ShippingFee = 0,
        TotalAmount = totalAmount,
        CouponId = couponId,
        CouponCode = "SQL-TEST",
        CreatedAt = createdAt ?? DateTime.UtcNow,
        PaidAt = paymentStatus == PaymentStatus.Paid ? createdAt ?? DateTime.UtcNow : null
    };

    private static string NewCodePrefix() => $"SQL-{Guid.NewGuid():N}"[..16].ToUpperInvariant();

    private static void AssertConflictCode(IActionResult result, string code)
    {
        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, response.StatusCode);
        Assert.Equal(code, Assert.IsAssignableFrom<ProblemDetails>(response.Value).Extensions["code"]);
    }

    private static async Task<TestDatabaseScope> OpenTestDatabaseAsync()
    {
        var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        var options = TestOptions(guard);
        var db = new AppDbContext(options);
        try
        {
            var transaction = await db.Database.BeginTransactionAsync();
            return new TestDatabaseScope(db, transaction);
        }
        catch
        {
            await db.DisposeAsync();
            throw;
        }
    }

    private static DbContextOptions<AppDbContext> TestOptions(CouponTestDatabaseGuard guard) =>
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(guard.ConnectionString.ConnectionString, sql => sql.CommandTimeout(15))
            .Options;

    private sealed class TestDatabaseScope(
        AppDbContext db,
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction) : IAsyncDisposable
    {
        public AppDbContext Db { get; } = db;

        public async ValueTask DisposeAsync()
        {
            await transaction.RollbackAsync();
            await transaction.DisposeAsync();
            await Db.DisposeAsync();
        }
    }
}
