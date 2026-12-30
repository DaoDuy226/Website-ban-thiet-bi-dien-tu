using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Admin;
using ElectronicsStore.Api.Dtos.Coupons;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Reporting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[Collection(CouponSqlServerCollection.Name)]
public sealed class AdminReportingStatsSqlIntegrationTests
{
    [Fact]
    public void DashboardRevenueSqlSelectsBigintInputsWithoutPrematureDecimalCast()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=unused;Encrypt=True;TrustServerCertificate=False")
            .Options);
        var sql = db.Orders.AsNoTracking()
            .RevenueInputs(new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc))
            .ToQueryString();

        Assert.Contains("[o].[TotalAmount]", sql, StringComparison.Ordinal);
        Assert.Contains("[o].[ShippingFee]", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("CAST(", sql, StringComparison.OrdinalIgnoreCase);
    }

    [CouponSqlServerFact]
    public async Task DashboardAndPromotionStatsUseTheSamePaidEligibilityPaidAtRangeAndCouponRevenue()
    {
        var guard = await VerifiedGuardAsync();
        Fixture? fixture = null;
        try
        {
            fixture = await SeedAsync(guard);
            await using var db = TestDb(guard);

            var dashboardController = new AdminDashboardController(db)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
            };
            var dashboardResult = await dashboardController.Get(new DashboardQuery
            {
                From = new DateOnly(2026, 12, 24),
                To = new DateOnly(2026, 12, 24)
            }, CancellationToken.None);
            var promotionResult = await new AdminCouponsController(db).PromotionStatistics(
                "2026-12-24", "2026-12-24", CancellationToken.None);

            var dashboard = Assert.IsType<DashboardDto>(Assert.IsType<OkObjectResult>(dashboardResult.Result).Value);
            var promotion = Assert.IsType<AdminPromotionStatsDto>(Assert.IsType<OkObjectResult>(promotionResult.Result).Value);
            var coupon = Assert.Single(promotion.Coupons);
            var flashSale = Assert.Single(promotion.FlashSales);

            Assert.Equal(2, dashboard.PaidOrderCount);
            Assert.Equal(3100, dashboard.Revenue);
            Assert.Equal(3100, Assert.Single(dashboard.RevenueByDay).Revenue);
            Assert.Equal(3100, coupon.Revenue);
            Assert.Equal(21, flashSale.QuantitySold);
            Assert.Equal(3400, flashSale.Revenue);
            Assert.Equal(fixture.CouponCode, coupon.Code);
            Assert.Equal(fixture.FlashSaleId, flashSale.FlashSaleId);
        }
        finally
        {
            if (fixture is not null)
                await CleanupAsync(guard, fixture);
        }
    }

    [CouponSqlServerFact]
    public async Task DashboardAndPromotionStatsReturnValidationErrorWhenRevenueExceedsLongRange()
    {
        var guard = await VerifiedGuardAsync();
        Fixture? fixture = null;
        try
        {
            fixture = await SeedAsync(guard);
            await using (var db = TestDb(guard))
            {
                var coupon = await db.Coupons.SingleAsync(item => item.Id == fixture.CouponId);
                var product = await db.Products.SingleAsync(item => item.Id == fixture.ProductId);
                var variant = await db.ProductVariants.SingleAsync(item => item.ProductId == fixture.ProductId);
                var saleItemId = await db.FlashSaleItems.Where(item => item.FlashSaleId == fixture.FlashSaleId)
                    .Select(item => item.Id).SingleAsync();
                var paidAt = new DateTime(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);
                db.Orders.AddRange(
                    NewOrder("amount-overflow-a", fixture.UserId, coupon, product, variant, saleItemId, "overflow-a",
                        PaymentMethod.Cod, OrderStatus.Delivered, PaymentStatus.Paid, paidAt, paidAt,
                        long.MaxValue, 0, 0, 1),
                    NewOrder("amount-overflow-b", fixture.UserId, coupon, product, variant, saleItemId, "overflow-b",
                        PaymentMethod.Cod, OrderStatus.Delivered, PaymentStatus.Paid, paidAt, paidAt,
                        long.MaxValue, 0, 0, 1));
                await db.SaveChangesAsync();
            }

            await using var reportDb = TestDb(guard);
            var dashboardController = new AdminDashboardController(reportDb)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
            };
            var dashboard = await dashboardController.Get(new DashboardQuery
            {
                From = new DateOnly(2026, 12, 24),
                To = new DateOnly(2026, 12, 24)
            }, CancellationToken.None);
            var promotion = await new AdminCouponsController(reportDb).PromotionStatistics(
                "2026-12-24", "2026-12-24", CancellationToken.None);

            AssertValidationError(dashboard.Result);
            AssertValidationError(promotion.Result);
        }
        finally
        {
            if (fixture is not null)
                await CleanupAsync(guard, fixture);
        }
    }

    private static async Task<CouponTestDatabaseGuard> VerifiedGuardAsync()
    {
        var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        return guard;
    }

    private static async Task<Fixture> SeedAsync(CouponTestDatabaseGuard guard)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var userId = $"report-test-{suffix}";
        var category = new Category { Name = $"Report {suffix}", Slug = $"report-cat-{suffix}" };
        var brand = new Brand { Name = $"Report {suffix}", Slug = $"report-brand-{suffix}" };
        var product = new Product
        {
            Name = $"Report {suffix}", Slug = $"report-product-{suffix}", Category = category, Brand = brand,
            IsActive = true
        };
        var variant = new ProductVariant
        {
            Name = "Reporting variant", Sku = $"RPT-{suffix[..20]}", Price = 2000,
            StockQuantity = 100, IsActive = true, Product = product
        };
        var flashSale = new FlashSale
        {
            Name = $"Report Sale {suffix}", StartsAt = DateTime.UtcNow.AddDays(-1),
            EndsAt = DateTime.UtcNow.AddDays(1), IsActive = true,
            Items = [new FlashSaleItem { ProductVariant = variant, SalePrice = 1000, Quantity = 100, SoldCount = 0 }]
        };
        var coupon = new Coupon
        {
            Code = $"REPORT-{suffix[..20]}".ToUpperInvariant(), DiscountType = DiscountType.FixedAmount,
            DiscountValue = 100, MinOrderAmount = 0, StartsAt = DateTime.UtcNow.AddDays(-1),
            EndsAt = DateTime.UtcNow.AddDays(1), UsageLimit = 100, UsedCount = 0, IsActive = true
        };
        var user = new AppUser
        {
            Id = userId, UserName = userId, NormalizedUserName = userId.ToUpperInvariant(),
            Email = $"{suffix}@reporting.test", NormalizedEmail = $"{suffix}@REPORTING.TEST",
            FullName = "Reporting SQL test", SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString()
        };

        await using var db = TestDb(guard);
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.AddRange(category, brand, product, flashSale, coupon, user);
        await db.SaveChangesAsync();

        var saleItemId = flashSale.Items.Single().Id;
        var paidAtStart = new DateTime(2026, 12, 23, 17, 0, 0, DateTimeKind.Utc);
        var paidAtEndExclusive = new DateTime(2026, 12, 24, 17, 0, 0, DateTimeKind.Utc);
        var orders = new[]
        {
            NewOrder(suffix, userId, coupon, product, variant, saleItemId, "cod", PaymentMethod.Cod,
                OrderStatus.Delivered, PaymentStatus.Paid, createdAt: paidAtStart.AddHours(1), paidAt: paidAtStart,
                lineTotal: 1200, discount: 100, shipping: 100, quantity: 2),
            NewOrder(suffix, userId, coupon, product, variant, saleItemId, "vnpay", PaymentMethod.VnPay,
                OrderStatus.PendingConfirmation, PaymentStatus.Paid,
                createdAt: new DateTime(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc),
                paidAt: new DateTime(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc),
                lineTotal: 2200, discount: 200, shipping: 200, quantity: 1,
                attemptStatus: PaymentAttemptStatus.Succeeded),
            NewOrder(suffix, userId, coupon, product, variant, saleItemId, "paid-no-order-paid-at", PaymentMethod.Cod,
                OrderStatus.Delivered, PaymentStatus.Paid, createdAt: paidAtStart.AddHours(2), paidAt: null,
                lineTotal: 900, discount: 0, shipping: 0, quantity: 3),
            NewOrder(suffix, userId, coupon, product, variant, saleItemId, "unpaid-with-paid-at", PaymentMethod.VnPay,
                OrderStatus.PendingPayment, PaymentStatus.Unpaid, createdAt: paidAtStart.AddHours(3),
                paidAt: paidAtStart.AddHours(4), lineTotal: 700, discount: 0, shipping: 0, quantity: 5,
                attemptStatus: PaymentAttemptStatus.Expired),
            NewOrder(suffix, userId, coupon, product, variant, saleItemId, "unpaid-failed", PaymentMethod.VnPay,
                OrderStatus.PendingPayment, PaymentStatus.Unpaid, createdAt: paidAtStart.AddHours(4), paidAt: null,
                lineTotal: 500, discount: 0, shipping: 0, quantity: 4,
                attemptStatus: PaymentAttemptStatus.Failed),
            NewOrder(suffix, userId, coupon, product, variant, saleItemId, "cancelled", PaymentMethod.VnPay,
                OrderStatus.Cancelled, PaymentStatus.Paid, createdAt: paidAtStart.AddHours(5),
                paidAt: paidAtStart.AddHours(6), lineTotal: 1500, discount: 0, shipping: 0, quantity: 6,
                attemptStatus: PaymentAttemptStatus.Succeeded),
            NewOrder(suffix, userId, coupon, product, variant, saleItemId, "end-boundary", PaymentMethod.VnPay,
                OrderStatus.PendingConfirmation, PaymentStatus.Paid, createdAt: paidAtStart.AddHours(6),
                paidAt: paidAtEndExclusive, lineTotal: 1600, discount: 100, shipping: 100, quantity: 7,
                attemptStatus: PaymentAttemptStatus.Succeeded)
        };
        db.Orders.AddRange(orders);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return new Fixture(userId, category.Id, brand.Id, product.Id, coupon.Id, coupon.Code,
            flashSale.Id, orders.Select(order => order.Id).ToArray());
    }

    private static Order NewOrder(
        string suffix,
        string userId,
        Coupon coupon,
        Product product,
        ProductVariant variant,
        int flashSaleItemId,
        string key,
        PaymentMethod paymentMethod,
        OrderStatus orderStatus,
        PaymentStatus paymentStatus,
        DateTime createdAt,
        DateTime? paidAt,
        long lineTotal,
        long discount,
        long shipping,
        int quantity,
        PaymentAttemptStatus? attemptStatus = null)
    {
        var order = new Order
        {
            OrderNumber = $"R{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
            UserId = userId,
            RecipientName = "Reporting test",
            Phone = "0900000000",
            AddressLine = "Reporting test address",
            PaymentMethod = paymentMethod,
            OrderStatus = orderStatus,
            PaymentStatus = paymentStatus,
            Subtotal = lineTotal,
            DiscountAmount = discount,
            ShippingFee = shipping,
            TotalAmount = checked(lineTotal - discount + shipping),
            CouponId = coupon.Id,
            CouponCode = coupon.Code,
            CreatedAt = createdAt,
            PaidAt = paidAt,
            IdempotencyKey = $"report-{suffix}-{key}"
        };
        order.Items.Add(new OrderItem
        {
            ProductId = product.Id,
            VariantId = variant.Id,
            FlashSaleItemId = flashSaleItemId,
            ProductName = product.Name,
            VariantName = variant.Name,
            UnitPrice = lineTotal / quantity,
            Quantity = quantity,
            LineTotal = lineTotal
        });
        if (attemptStatus is PaymentAttemptStatus status)
        {
            order.Payments.Add(new Payment
            {
                Provider = "vnpay",
                Status = status,
                IsPrimary = status == PaymentAttemptStatus.Succeeded,
                Amount = order.TotalAmount,
                TxnRef = $"{suffix[..24]}-{key}",
                CreatedAt = createdAt,
                PaidAt = status == PaymentAttemptStatus.Succeeded ? paidAt : null
            });
        }
        return order;
    }

    private static async Task CleanupAsync(CouponTestDatabaseGuard guard, Fixture fixture)
    {
        await using var db = TestDb(guard);
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Orders.Where(order => order.UserId == fixture.UserId).ExecuteDeleteAsync();
        await db.FlashSales.Where(sale => sale.Id == fixture.FlashSaleId).ExecuteDeleteAsync();
        await db.Coupons.Where(coupon => coupon.Id == fixture.CouponId).ExecuteDeleteAsync();
        await db.Products.Where(product => product.Id == fixture.ProductId).ExecuteDeleteAsync();
        await db.Brands.Where(brand => brand.Id == fixture.BrandId).ExecuteDeleteAsync();
        await db.Categories.Where(category => category.Id == fixture.CategoryId).ExecuteDeleteAsync();
        await db.Users.Where(user => user.Id == fixture.UserId).ExecuteDeleteAsync();
        await transaction.CommitAsync();
    }

    private static AppDbContext TestDb(CouponTestDatabaseGuard guard) => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(guard.ConnectionString.ConnectionString, sql => sql.CommandTimeout(15))
            .Options);

    private static void AssertValidationError(IActionResult? result)
    {
        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, response.StatusCode);
        Assert.Equal("REPORT_AMOUNT_OVERFLOW", Assert.IsAssignableFrom<ProblemDetails>(response.Value).Extensions["code"]);
    }

    private sealed record Fixture(
        string UserId,
        int CategoryId,
        int BrandId,
        int ProductId,
        int CouponId,
        string CouponCode,
        int FlashSaleId,
        IReadOnlyList<int> OrderIds);
}
