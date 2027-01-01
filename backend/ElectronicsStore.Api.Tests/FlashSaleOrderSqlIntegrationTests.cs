using System.Data;
using System.Data.Common;
using System.Security.Claims;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Admin;
using ElectronicsStore.Api.Dtos.Coupons;
using ElectronicsStore.Api.Dtos.Orders;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Checkout;
using ElectronicsStore.Api.Services.Payments;
using ElectronicsStore.Api.Services.Orders;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[Collection(CouponSqlServerCollection.Name)]
public sealed class FlashSaleOrderSqlIntegrationTests
{
    [CouponSqlServerFact]
    public async Task CreateOrderUsesFlashSalePriceAndReservesWholeLineQuantity()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = NewFixture(cartQuantity: 2, flashSaleQuantity: 5);
        try
        {
            await SeedAsync(guard, fixture);

            var result = await CreateOrderAsync(guard, fixture, expectedTotal: 1400);

            var created = Assert.IsType<ObjectResult>(result);
            Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
            var response = Assert.IsType<OrderResponse>(created.Value);
            Assert.Equal(1400, response.Subtotal);
            Assert.Equal(1400, response.TotalAmount);

            await using var verify = new AppDbContext(TestOptions(guard));
            var order = await verify.Orders.AsNoTracking()
                .Include(candidate => candidate.Items)
                .SingleAsync(candidate => candidate.UserId == fixture.UserId
                                          && candidate.IdempotencyKey == fixture.OrderKey);
            var item = Assert.Single(order.Items);
            Assert.Equal(fixture.FlashSaleItemId, item.FlashSaleItemId);
            Assert.Equal(700, item.UnitPrice);
            Assert.Equal(2, item.Quantity);
            Assert.Equal(1400, item.LineTotal);
            Assert.Equal(8, await verify.ProductVariants.Where(v => v.Id == fixture.VariantId)
                .Select(v => v.StockQuantity).SingleAsync());
            Assert.Equal(2, await verify.FlashSaleItems.Where(i => i.Id == fixture.FlashSaleItemId)
                .Select(i => i.SoldCount).SingleAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [CouponSqlServerFact]
    public async Task FailedFlashSaleReservationRollsBackOrderStockAndItsOwnSoldCountChange()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = NewFixture(cartQuantity: 2, flashSaleQuantity: 2);
        try
        {
            await SeedAsync(guard, fixture);
            var competitor = new CompetingReservationInterceptor(
                guard.ConnectionString.ConnectionString, fixture.VariantId, fixture.FlashSaleItemId);

            var result = await CreateOrderAsync(guard, fixture, expectedTotal: 1400, competitor);

            AssertProblem(result, StatusCodes.Status409Conflict, "FLASH_SALE_CHANGED");
            await using var verify = new AppDbContext(TestOptions(guard));
            Assert.Equal(9, await verify.ProductVariants.Where(v => v.Id == fixture.VariantId)
                .Select(v => v.StockQuantity).SingleAsync());
            Assert.Equal(1, await verify.FlashSaleItems.Where(i => i.Id == fixture.FlashSaleItemId)
                .Select(i => i.SoldCount).SingleAsync());
            Assert.False(await verify.Orders.AnyAsync(order => order.UserId == fixture.UserId
                                                               && order.IdempotencyKey == fixture.OrderKey));
            Assert.True(await verify.CartItems.AnyAsync(item => item.Cart.UserId == fixture.UserId
                                                                 && item.VariantId == fixture.VariantId
                                                                 && item.Quantity == 2));
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [CouponSqlServerFact]
    public async Task CouponChangeAfterFlashSaleReservationRollsBackStockReservationAndCouponConsumption()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = NewFixture(cartQuantity: 2, flashSaleQuantity: 5, includeCoupon: true);
        try
        {
            await SeedAsync(guard, fixture);
            var couponChange = new CouponChangeAfterReservationInterceptor(
                guard.ConnectionString.ConnectionString, fixture.CouponId);

            var result = await CreateOrderAsync(
                guard, fixture, expectedTotal: 1300, couponChange, fixture.CouponCode);

            AssertProblem(result, StatusCodes.Status409Conflict, "COUPON_UNAVAILABLE");
            Assert.True(couponChange.CouponWasChanged);
            await using var verify = new AppDbContext(TestOptions(guard));
            Assert.Equal(10, await verify.ProductVariants.Where(v => v.Id == fixture.VariantId)
                .Select(v => v.StockQuantity).SingleAsync());
            Assert.Equal(0, await verify.FlashSaleItems.Where(i => i.Id == fixture.FlashSaleItemId)
                .Select(i => i.SoldCount).SingleAsync());
            Assert.False(await verify.Orders.AnyAsync(order => order.UserId == fixture.UserId
                                                               && order.IdempotencyKey == fixture.OrderKey));
            var coupon = await verify.Coupons.AsNoTracking().SingleAsync(c => c.Id == fixture.CouponId);
            Assert.Equal(150, coupon.DiscountValue);
            Assert.Equal(0, coupon.UsedCount);
            Assert.True(await verify.CartItems.AnyAsync(item => item.Cart.UserId == fixture.UserId
                                                                 && item.VariantId == fixture.VariantId));
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [CouponSqlServerFact]
    public async Task CancellingOrderReleasesFlashSaleAndStockOnce()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = NewFixture(cartQuantity: 2, flashSaleQuantity: 5);
        try
        {
            await SeedAsync(guard, fixture);
            var createResult = await CreateOrderAsync(guard, fixture, expectedTotal: 1400);
            var created = Assert.IsType<ObjectResult>(createResult);
            Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
            var response = Assert.IsType<OrderResponse>(created.Value);

            await using var adminDb = new AppDbContext(TestOptions(guard));
            var admin = new AdminOrdersController(adminDb, new OrderLifecycleService(adminDb));
            admin.ControllerContext = ControllerContext();
            var cancelled = await admin.UpdateStatus(response.OrderId, new UpdateOrderStatusRequest
            {
                ExpectedOrderStatus = "pending_confirmation",
                OrderStatus = "cancelled"
            }, CancellationToken.None);
            Assert.IsType<OkObjectResult>(cancelled.Result);

            await using (var verify = new AppDbContext(TestOptions(guard)))
            {
                Assert.Equal(10, await verify.ProductVariants.Where(v => v.Id == fixture.VariantId)
                    .Select(v => v.StockQuantity).SingleAsync());
                Assert.Equal(0, await verify.FlashSaleItems.Where(i => i.Id == fixture.FlashSaleItemId)
                    .Select(i => i.SoldCount).SingleAsync());
            }

            var repeated = await admin.UpdateStatus(response.OrderId, new UpdateOrderStatusRequest
            {
                ExpectedOrderStatus = "pending_confirmation",
                OrderStatus = "cancelled"
            }, CancellationToken.None);
            AssertProblem(repeated.Result!, StatusCodes.Status409Conflict, "ORDER_STATUS_CONFLICT");

            await using var final = new AppDbContext(TestOptions(guard));
            Assert.Equal(10, await final.ProductVariants.Where(v => v.Id == fixture.VariantId)
                .Select(v => v.StockQuantity).SingleAsync());
            Assert.Equal(0, await final.FlashSaleItems.Where(i => i.Id == fixture.FlashSaleItemId)
                .Select(i => i.SoldCount).SingleAsync());
            Assert.Equal(OrderStatus.Cancelled, await final.Orders.Where(order => order.Id == response.OrderId)
                .Select(order => order.OrderStatus).SingleAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [CouponSqlServerFact]
    public async Task CancellingOrderReturnsCouponUsageOnce()
    {
        const int initialUsedCount = 3;
        var guard = await VerifiedGuardAsync();
        var fixture = NewFixture(cartQuantity: 2, flashSaleQuantity: 5, includeCoupon: true);
        try
        {
            await SeedAsync(guard, fixture);
            // Bắt đầu từ số lớn hơn 0 để phát hiện được trường hợp bị trừ hai lần
            await using (var seed = new AppDbContext(TestOptions(guard)))
            {
                await seed.Coupons.Where(c => c.Id == fixture.CouponId)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedCount, initialUsedCount));
            }

            // Tạo đơn có coupon: UsedCount tăng đúng 1
            var createResult = await CreateOrderAsync(
                guard, fixture, expectedTotal: 1300, couponCode: fixture.CouponCode);
            var created = Assert.IsType<ObjectResult>(createResult);
            Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
            var response = Assert.IsType<OrderResponse>(created.Value);
            Assert.Equal(initialUsedCount + 1, await CouponUsedCountAsync(guard, fixture));

            // Hủy đơn: UsedCount về giá trị ban đầu
            await using var adminDb = new AppDbContext(TestOptions(guard));
            var admin = new AdminOrdersController(adminDb, new OrderLifecycleService(adminDb));
            admin.ControllerContext = ControllerContext();
            var cancelled = await admin.UpdateStatus(response.OrderId, new UpdateOrderStatusRequest
            {
                ExpectedOrderStatus = "pending_confirmation",
                OrderStatus = "cancelled"
            }, CancellationToken.None);
            Assert.IsType<OkObjectResult>(cancelled.Result);
            Assert.Equal(initialUsedCount, await CouponUsedCountAsync(guard, fixture));

            // Hủy lần hai: trả 409 và UsedCount không giảm thêm
            var repeated = await admin.UpdateStatus(response.OrderId, new UpdateOrderStatusRequest
            {
                ExpectedOrderStatus = "pending_confirmation",
                OrderStatus = "cancelled"
            }, CancellationToken.None);
            AssertProblem(repeated.Result!, StatusCodes.Status409Conflict, "ORDER_STATUS_CONFLICT");
            Assert.Equal(initialUsedCount, await CouponUsedCountAsync(guard, fixture));
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [CouponSqlServerFact]
    public async Task PromotionStatisticsAggregatesFlashSaleQuantityAndPaidRevenueByOrderDateAndStatus()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = NewFixture(cartQuantity: 1, flashSaleQuantity: 30);
        try
        {
            await SeedAsync(guard, fixture);
            var day = new DateTime(2048, 3, 4, 0, 0, 0, DateTimeKind.Utc);
            await using (var seed = new AppDbContext(TestOptions(guard)))
            {
                seed.Orders.AddRange(
                    HistoricalOrder(fixture, day.AddHours(8), OrderStatus.Delivered, PaymentStatus.Paid,
                        quantity: 2, lineTotal: 1400, suffix: "paid"),
                    HistoricalOrder(fixture, day.AddHours(9), OrderStatus.PendingConfirmation, PaymentStatus.Unpaid,
                        quantity: 3, lineTotal: 2100, suffix: "unpaid"),
                    HistoricalOrder(fixture, day.AddHours(10), OrderStatus.Cancelled, PaymentStatus.Paid,
                        quantity: 7, lineTotal: 4900, suffix: "cancelled"),
                    HistoricalOrder(fixture, day.AddDays(1), OrderStatus.Delivered, PaymentStatus.Paid,
                        quantity: 11, lineTotal: 7700, suffix: "next-day"));
                await seed.SaveChangesAsync();
            }

            await using var db = new AppDbContext(TestOptions(guard));
            var result = await new AdminCouponsController(db)
                .PromotionStatistics("2048-03-04", "2048-03-04", CancellationToken.None);

            var response = Assert.IsType<AdminPromotionStatsDto>(
                Assert.IsType<OkObjectResult>(result.Result).Value);
            Assert.Empty(response.Coupons);
            var flashSale = Assert.Single(response.FlashSales);
            Assert.Equal(fixture.FlashSaleId, flashSale.FlashSaleId);
            Assert.Equal(fixture.SaleName, flashSale.Name);
            Assert.Equal(5, flashSale.QuantitySold);
            Assert.Equal(1400, flashSale.Revenue);
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    private static async Task<CouponTestDatabaseGuard> VerifiedGuardAsync()
    {
        var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        return guard;
    }

    private static TestFixture NewFixture(int cartQuantity, int flashSaleQuantity, bool includeCoupon = false)
    {
        var suffix = Guid.NewGuid().ToString("N");
        return new TestFixture
        {
            UserId = $"flash-sale-test-{suffix}",
            CategorySlug = $"fs-cat-{suffix}",
            BrandSlug = $"fs-brand-{suffix}",
            ProductSlug = $"fs-product-{suffix}",
            Sku = $"FS-{suffix[..20]}",
            SaleName = $"FS Sale {suffix}",
            CouponCode = includeCoupon ? $"FS-COUPON-{suffix[..20]}".ToUpperInvariant() : null,
            OrderKey = $"fs-order-{suffix}",
            VariantPrice = 1000,
            SalePrice = 700,
            CartQuantity = cartQuantity,
            FlashSaleQuantity = flashSaleQuantity
        };
    }

    private static async Task SeedAsync(CouponTestDatabaseGuard guard, TestFixture fixture)
    {
        var now = DateTime.UtcNow;
        var user = new AppUser
        {
            Id = fixture.UserId,
            UserName = fixture.UserId,
            NormalizedUserName = fixture.UserId.ToUpperInvariant(),
            FullName = "Flash Sale SQL integration test"
        };
        var category = new Category { Name = "Flash Sale test category", Slug = fixture.CategorySlug };
        var brand = new Brand { Name = "Flash Sale test brand", Slug = fixture.BrandSlug };
        var product = new Product
        {
            Name = "Flash Sale test product",
            Slug = fixture.ProductSlug,
            Category = category,
            Brand = brand,
            IsActive = true
        };
        var variant = new ProductVariant
        {
            Name = "Flash Sale test variant",
            Sku = fixture.Sku,
            Price = fixture.VariantPrice,
            StockQuantity = 10,
            IsActive = true,
            Product = product
        };
        var saleItem = new FlashSaleItem
        {
            ProductVariant = variant,
            SalePrice = fixture.SalePrice,
            Quantity = fixture.FlashSaleQuantity
        };
        var sale = new FlashSale
        {
            Name = fixture.SaleName,
            StartsAt = now.AddHours(-1),
            EndsAt = now.AddHours(1),
            IsActive = true,
            Items = [saleItem]
        };
        var cart = new Cart
        {
            User = user,
            Version = 1,
            Items = [new CartItem { Variant = variant, Quantity = fixture.CartQuantity }]
        };

        await using var db = new AppDbContext(TestOptions(guard));
        db.AddRange(user, category, brand, product, sale, cart);
        if (fixture.CouponCode is not null)
        {
            var coupon = new Coupon
            {
                Code = fixture.CouponCode,
                DiscountType = DiscountType.FixedAmount,
                DiscountValue = 100,
                MinOrderAmount = 0,
                StartsAt = now.AddDays(-1),
                EndsAt = now.AddDays(1),
                UsageLimit = 20,
                UsedCount = 0,
                IsActive = true
            };
            db.Coupons.Add(coupon);
        }

        await db.SaveChangesAsync();
        fixture.CategoryId = category.Id;
        fixture.BrandId = brand.Id;
        fixture.ProductId = product.Id;
        fixture.VariantId = variant.Id;
        fixture.FlashSaleId = sale.Id;
        fixture.FlashSaleItemId = saleItem.Id;
        fixture.CouponId = fixture.CouponCode is null
            ? null
            : await db.Coupons.Where(c => c.Code == fixture.CouponCode)
                .Select(c => (int?)c.Id).SingleAsync();
    }

    private static async Task<IActionResult> CreateOrderAsync(
        CouponTestDatabaseGuard guard,
        TestFixture fixture,
        long expectedTotal,
        DbCommandInterceptor? interceptor = null,
        string? couponCode = null)
    {
        await using var db = new AppDbContext(TestOptions(guard, interceptor));
        var controller = new OrdersController(
            db,
            NullLogger<OrdersController>.Instance,
            vnPay: null!,
            new CheckoutPricingService(db),
            new OrderLifecycleService(db),
            Options.Create(new VnPayOptions()),
            vnPayOptionsValidator: null!);
        controller.ControllerContext = ControllerContext(fixture.UserId);
        return await controller.Create(Request(fixture, expectedTotal, couponCode), fixture.OrderKey,
            CancellationToken.None);
    }

    private static CreateOrderRequest Request(TestFixture fixture, long expectedTotal, string? couponCode) => new()
    {
        CartVersion = "cart-1",
        PaymentMethod = "cod",
        ShippingAddress = new ShippingAddressRequest
        {
            RecipientName = "Flash Sale SQL test",
            Phone = "0900000000",
            AddressLine = "SQL test address"
        },
        Items = [new CheckoutItemRequest { VariantId = fixture.VariantId, Quantity = fixture.CartQuantity }],
        ExpectedTotalAmount = expectedTotal,
        CouponCode = couponCode
    };

    private static ControllerContext ControllerContext(string? userId = null)
    {
        var httpContext = new DefaultHttpContext();
        if (userId is not null)
        {
            httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(AppClaimTypes.UserId, userId)], "SQL integration test"));
        }
        return new ControllerContext { HttpContext = httpContext };
    }

    private static Order HistoricalOrder(
        TestFixture fixture,
        DateTime createdAt,
        OrderStatus orderStatus,
        PaymentStatus paymentStatus,
        int quantity,
        long lineTotal,
        string suffix)
    {
        var order = new Order
        {
            OrderNumber = $"FS{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
            UserId = fixture.UserId,
            RecipientName = "Flash Sale stats test",
            Phone = "0900000000",
            AddressLine = "SQL test address",
            PaymentMethod = PaymentMethod.Cod,
            OrderStatus = orderStatus,
            PaymentStatus = paymentStatus,
            Subtotal = lineTotal,
            TotalAmount = lineTotal,
            CreatedAt = createdAt,
            PaidAt = paymentStatus == PaymentStatus.Paid ? createdAt : null,
            IdempotencyKey = $"{fixture.OrderKey}-{suffix}"
        };
        order.Items.Add(new OrderItem
        {
            ProductId = fixture.ProductId,
            VariantId = fixture.VariantId,
            FlashSaleItemId = fixture.FlashSaleItemId,
            ProductName = "Flash Sale test product",
            VariantName = "Flash Sale test variant",
            UnitPrice = fixture.SalePrice,
            Quantity = quantity,
            LineTotal = lineTotal
        });
        return order;
    }

    private static async Task<int> CouponUsedCountAsync(CouponTestDatabaseGuard guard, TestFixture fixture)
    {
        await using var db = new AppDbContext(TestOptions(guard));
        return await db.Coupons.Where(c => c.Id == fixture.CouponId).Select(c => c.UsedCount).SingleAsync();
    }

    private static async Task CleanupAsync(CouponTestDatabaseGuard guard, TestFixture fixture)
    {
        await using var db = new AppDbContext(TestOptions(guard));
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await db.Orders.Where(order => order.UserId == fixture.UserId).ExecuteDeleteAsync();
        await db.Carts.Where(cart => cart.UserId == fixture.UserId).ExecuteDeleteAsync();
        if (fixture.CouponCode is not null)
            await db.Coupons.Where(coupon => coupon.Code == fixture.CouponCode).ExecuteDeleteAsync();
        await db.FlashSales.Where(sale => sale.Name == fixture.SaleName).ExecuteDeleteAsync();
        await db.Products.Where(product => product.Slug == fixture.ProductSlug).ExecuteDeleteAsync();
        await db.Brands.Where(brand => brand.Slug == fixture.BrandSlug).ExecuteDeleteAsync();
        await db.Categories.Where(category => category.Slug == fixture.CategorySlug).ExecuteDeleteAsync();
        await db.Users.Where(user => user.Id == fixture.UserId).ExecuteDeleteAsync();
        await transaction.CommitAsync();
    }

    private static DbContextOptions<AppDbContext> TestOptions(
        CouponTestDatabaseGuard guard,
        DbCommandInterceptor? interceptor = null)
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(guard.ConnectionString.ConnectionString, sql => sql.CommandTimeout(15));
        if (interceptor is not null)
            builder.AddInterceptors(interceptor);
        return builder.Options;
    }

    private static void AssertProblem(IActionResult result, int statusCode, string code)
    {
        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal(code, Assert.IsAssignableFrom<ProblemDetails>(response.Value).Extensions["code"]);
    }

    private sealed class TestFixture
    {
        public required string UserId { get; init; }
        public required string CategorySlug { get; init; }
        public required string BrandSlug { get; init; }
        public required string ProductSlug { get; init; }
        public required string Sku { get; init; }
        public required string SaleName { get; init; }
        public required string? CouponCode { get; init; }
        public required string OrderKey { get; init; }
        public required long VariantPrice { get; init; }
        public required long SalePrice { get; init; }
        public required int CartQuantity { get; init; }
        public required int FlashSaleQuantity { get; init; }
        public int CategoryId { get; set; }
        public int BrandId { get; set; }
        public int ProductId { get; set; }
        public int VariantId { get; set; }
        public int FlashSaleId { get; set; }
        public int FlashSaleItemId { get; set; }
        public int? CouponId { get; set; }
    }

    private sealed class CompetingReservationInterceptor(
        string connectionString,
        int variantId,
        int flashSaleItemId) : DbCommandInterceptor
    {
        private int applied;

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("UPDATE", StringComparison.OrdinalIgnoreCase)
                && command.CommandText.Contains("ProductVariants", StringComparison.OrdinalIgnoreCase)
                && Interlocked.Exchange(ref applied, 1) == 0)
            {
                await using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync(cancellationToken);
                await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
                await ExecuteAsync(connection, transaction,
                    "UPDATE ProductVariants SET StockQuantity = StockQuantity - 1 " +
                    "WHERE Id = @id AND StockQuantity > 0;", variantId, cancellationToken);
                await ExecuteAsync(connection, transaction,
                    "UPDATE FlashSaleItems SET SoldCount = SoldCount + 1 " +
                    "WHERE Id = @id AND SoldCount + 1 <= Quantity;", flashSaleItemId, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            return result;
        }
    }

    private sealed class CouponChangeAfterReservationInterceptor(
        string connectionString,
        int? couponId) : DbCommandInterceptor
    {
        private int changed;
        public bool CouponWasChanged => Volatile.Read(ref changed) == 1;

        public override async ValueTask<int> NonQueryExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            int result,
            CancellationToken cancellationToken = default)
        {
            if (couponId is int id
                && command.CommandText.Contains("UPDATE", StringComparison.OrdinalIgnoreCase)
                && command.CommandText.Contains("FlashSaleItems", StringComparison.OrdinalIgnoreCase)
                && Interlocked.Exchange(ref changed, 1) == 0)
            {
                await using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync(cancellationToken);
                await using var commandToChangeCoupon = connection.CreateCommand();
                commandToChangeCoupon.CommandText =
                    "UPDATE Coupons SET DiscountValue = 150 WHERE Id = @id AND DiscountValue = 100;";
                commandToChangeCoupon.Parameters.AddWithValue("@id", id);
                if (await commandToChangeCoupon.ExecuteNonQueryAsync(cancellationToken) != 1)
                    throw new InvalidOperationException("The test could not change the coupon after reservation.");
            }

            return result;
        }
    }

    private static async Task ExecuteAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string sql,
        int id,
        CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.AddWithValue("@id", id);
        if (await command.ExecuteNonQueryAsync(ct) != 1)
            throw new InvalidOperationException("The simulated competing reservation did not update one row.");
    }
}
