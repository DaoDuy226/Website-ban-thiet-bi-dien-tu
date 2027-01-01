using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Dtos.Admin;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Marketing;
using ElectronicsStore.Api.Services.Orders;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class OrderLifecycleSqlCollection
{
    public const string Name = "Order lifecycle SQL integration";
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class OrderLifecycleSqlFactAttribute : FactAttribute
{
    public OrderLifecycleSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING")))
            Skip = "Requires the isolated ElectronicsStore_CouponTests SQL Server database.";
    }
}

[Collection(OrderLifecycleSqlCollection.Name)]
public sealed partial class OrderLifecycleSqlIntegrationTests
{
    [OrderLifecycleSqlFact]
    public async Task FlashSaleSelectionRequiresWholeQuantityAndReservationIsAtomic()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.Cod, quantity: 2, soldCount: 8, withCoupon: false);
        try
        {
            await using var db = CreateContext(guard);
            var tooFew = await FlashSalePricing.LoadActivePricesAsync(db,
                new Dictionary<int, int> { [fixture.VariantId] = 3 }, DateTime.UtcNow, CancellationToken.None);
            Assert.False(tooFew.ContainsKey(fixture.VariantId));

            var enough = await FlashSalePricing.LoadActivePricesAsync(db,
                new Dictionary<int, int> { [fixture.VariantId] = 2 }, DateTime.UtcNow, CancellationToken.None);
            var selected = Assert.IsType<ActiveFlashSalePrice>(enough[fixture.VariantId]);
            Assert.False(await FlashSalePricing.TryReserveAsync(db, selected.FlashSaleItemId, fixture.VariantId, 3,
                selected.SalePrice, 1000, DateTime.UtcNow, CancellationToken.None));
            Assert.True(await FlashSalePricing.TryReserveAsync(db, selected.FlashSaleItemId, fixture.VariantId, 2,
                selected.SalePrice, 1000, DateTime.UtcNow, CancellationToken.None));
            Assert.Equal(10, await db.FlashSaleItems.Where(item => item.Id == selected.FlashSaleItemId)
                .Select(item => item.SoldCount).SingleAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task CancellingCodOrderTwiceRestoresStockCouponAndFlashSaleExactlyOnce()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.Cod, quantity: 2, soldCount: 2, withCoupon: true);
        try
        {
            await using var db = CreateContext(guard);
            var lifecycle = new OrderLifecycleService(db);
            Assert.Equal(OrderCancellationResult.Cancelled,
                await lifecycle.CancelCodOrderAsync(fixture.OrderId, fixture.UserId, CancellationToken.None));
            Assert.Equal(OrderCancellationResult.AlreadyCancelled,
                await lifecycle.CancelCodOrderAsync(fixture.OrderId, fixture.UserId, CancellationToken.None));

            Assert.Equal(OrderStatus.Cancelled, await db.Orders.Where(order => order.Id == fixture.OrderId)
                .Select(order => order.OrderStatus).SingleAsync());
            Assert.Equal(7, await db.ProductVariants.Where(variant => variant.Id == fixture.VariantId)
                .Select(variant => variant.StockQuantity).SingleAsync());
            Assert.Equal(0, await db.FlashSaleItems.Where(item => item.Id == fixture.FlashSaleItemId)
                .Select(item => item.SoldCount).SingleAsync());
            Assert.Equal(0, await db.Coupons.Where(coupon => coupon.Id == fixture.CouponId)
                .Select(coupon => coupon.UsedCount).SingleAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task AdminCancellationRestoresStockFlashSaleAndCouponExactlyOnce()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.Cod, quantity: 2, soldCount: 2, withCoupon: true);
        try
        {
            var result = await AdminCancelAsync(guard, fixture.OrderId, "pending_confirmation");
            Assert.IsType<OkObjectResult>(result.Result);

            await AssertReleasedResourcesAsync(guard, fixture, OrderStatus.Cancelled, 7, 0, 0);
            var repeated = await AdminCancelAsync(guard, fixture.OrderId, "pending_confirmation");
            AssertProblem(repeated.Result!, 409, "ORDER_STATUS_CONFLICT");
            await AssertReleasedResourcesAsync(guard, fixture, OrderStatus.Cancelled, 7, 0, 0);
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task ConcurrentAdminCancellationsReleaseResourcesOnlyOnce()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.Cod, quantity: 2, soldCount: 2, withCoupon: true);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var results = await Task.WhenAll(
                AdminCancelAsync(guard, fixture.OrderId, "pending_confirmation", timeout.Token),
                AdminCancelAsync(guard, fixture.OrderId, "pending_confirmation", timeout.Token))
                .WaitAsync(TimeSpan.FromSeconds(25));

            Assert.Equal(1, results.Count(result => result.Result is OkObjectResult));
            Assert.Equal(1, results.Count(result => result.Result is ObjectResult problem
                && problem.StatusCode == StatusCodes.Status409Conflict));
            await AssertReleasedResourcesAsync(guard, fixture, OrderStatus.Cancelled, 7, 0, 0);
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task AdminCancellationRacingCodCancellationReleasesResourcesOnlyOnce()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.Cod, quantity: 2, soldCount: 2, withCoupon: true);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var adminTask = AdminCancelAsync(guard, fixture.OrderId, "pending_confirmation", timeout.Token);
            var codTask = CancelCodAsync(guard, fixture.OrderId, fixture.UserId, timeout.Token);
            var adminResult = await adminTask.WaitAsync(TimeSpan.FromSeconds(25));
            var codResult = await codTask.WaitAsync(TimeSpan.FromSeconds(25));

            var adminSucceeded = adminResult.Result is OkObjectResult;
            Assert.Equal(adminSucceeded, codResult == OrderCancellationResult.AlreadyCancelled);
            Assert.Equal(adminSucceeded ? OrderCancellationResult.AlreadyCancelled : OrderCancellationResult.Cancelled,
                codResult);
            if (!adminSucceeded)
                AssertProblem(adminResult.Result!, StatusCodes.Status409Conflict, "ORDER_STATUS_CONFLICT");
            await AssertReleasedResourcesAsync(guard, fixture, OrderStatus.Cancelled, 7, 0, 0);
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task AdminCancellationRollsBackStockAndFlashSaleWhenCouponReleaseFails()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.Cod, quantity: 2, soldCount: 2, withCoupon: true);
        try
        {
            await using (var db = CreateContext(guard))
            {
                await db.Coupons.Where(coupon => coupon.Id == fixture.CouponId)
                    .ExecuteUpdateAsync(update => update.SetProperty(coupon => coupon.UsedCount, 0));
            }

            var result = await AdminCancelAsync(guard, fixture.OrderId, "pending_confirmation");
            AssertProblem(result.Result!, StatusCodes.Status409Conflict, "ORDER_RESOURCE_RELEASE_FAILED");
            await AssertReleasedResourcesAsync(guard, fixture, OrderStatus.PendingConfirmation, 5, 2, 0);
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task VnPayRetryDoesNotExtendFirstAttemptDeadlineAndExpiryRestoresResources()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 2, soldCount: 2, withCoupon: true,
            firstAttemptAge: TimeSpan.FromMinutes(20), retryAge: TimeSpan.FromMinutes(1));
        try
        {
            await using var db = CreateContext(guard);
            var cancelled = await new OrderLifecycleService(db).ExpireVnPayOrderIfDueAsync(
                fixture.OrderId, DateTime.UtcNow, CancellationToken.None);
            Assert.True(cancelled);
            Assert.Equal(OrderStatus.Cancelled, await db.Orders.Where(order => order.Id == fixture.OrderId)
                .Select(order => order.OrderStatus).SingleAsync());
            Assert.Equal(7, await db.ProductVariants.Where(variant => variant.Id == fixture.VariantId)
                .Select(variant => variant.StockQuantity).SingleAsync());
            Assert.Equal(0, await db.FlashSaleItems.Where(item => item.Id == fixture.FlashSaleItemId)
                .Select(item => item.SoldCount).SingleAsync());
            Assert.Equal(0, await db.Coupons.Where(coupon => coupon.Id == fixture.CouponId)
                .Select(coupon => coupon.UsedCount).SingleAsync());
            Assert.All(await db.Payments.Where(payment => payment.OrderId == fixture.OrderId)
                .Select(payment => payment.Status).ToListAsync(), status => Assert.Equal(PaymentAttemptStatus.Expired, status));
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task FailedFlashSaleReleaseRollsBackEarlierStockReleaseAndOrderState()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.Cod, quantity: 2, soldCount: 1, withCoupon: true);
        try
        {
            await using var db = CreateContext(guard);
            await Assert.ThrowsAsync<OrderResourceReleaseException>(() =>
                new OrderLifecycleService(db).CancelCodOrderAsync(fixture.OrderId, fixture.UserId, CancellationToken.None));

            Assert.Equal(OrderStatus.PendingConfirmation, await db.Orders.Where(order => order.Id == fixture.OrderId)
                .Select(order => order.OrderStatus).SingleAsync());
            Assert.Equal(5, await db.ProductVariants.Where(variant => variant.Id == fixture.VariantId)
                .Select(variant => variant.StockQuantity).SingleAsync());
            Assert.Equal(1, await db.FlashSaleItems.Where(item => item.Id == fixture.FlashSaleItemId)
                .Select(item => item.SoldCount).SingleAsync());
            Assert.Equal(1, await db.Coupons.Where(coupon => coupon.Id == fixture.CouponId)
                .Select(coupon => coupon.UsedCount).SingleAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task ExpirySweepContinuesPastFailedOrdersAndProcessesLaterKeysetPages()
    {
        var guard = await VerifiedGuardAsync();
        var suffix = Guid.NewGuid().ToString("N");
        var userId = $"expiry-{suffix}";
        var badOrderIds = new List<int>();
        var allOrderIds = new List<int>();
        var now = DateTime.UtcNow;
        var coupon = new Coupon
        {
            Code = $"EXPIRY{suffix[..20]}", DiscountType = DiscountType.FixedAmount,
            DiscountValue = 10, MinOrderAmount = 0, StartsAt = now.AddDays(-1),
            EndsAt = now.AddDays(1), UsageLimit = 10, UsedCount = 0
        };

        await using (var seedDb = CreateContext(guard))
        {
            await using var transaction = await seedDb.Database.BeginTransactionAsync();
            seedDb.Users.Add(new AppUser
            {
                Id = userId, UserName = userId, NormalizedUserName = userId.ToUpperInvariant(),
                Email = $"{suffix}@expiry.test", NormalizedEmail = $"{suffix}@EXPIRY.TEST",
                FullName = "Expiry Test", SecurityStamp = Guid.NewGuid().ToString(),
                ConcurrencyStamp = Guid.NewGuid().ToString()
            });
            seedDb.Coupons.Add(coupon);
            for (var index = 0; index < 105; index++)
            {
                var attemptCreatedAt = now.AddMinutes(-300 + index);
                var order = new Order
                {
                    OrderNumber = $"E{suffix[..12]}{index:D3}", UserId = userId,
                    RecipientName = "Expiry", Phone = "0900000000", AddressLine = "Test",
                    PaymentMethod = PaymentMethod.VnPay, OrderStatus = OrderStatus.PendingPayment,
                    PaymentStatus = PaymentStatus.Unpaid, Subtotal = 100, TotalAmount = 100,
                    Coupon = index < 2 ? coupon : null,
                    Payments = [new Payment
                    {
                        Provider = "vnpay", Status = PaymentAttemptStatus.Pending, Amount = 100,
                        TxnRef = $"{suffix[..28]}{index:D4}", CreatedAt = attemptCreatedAt,
                        ExpiresAt = attemptCreatedAt.AddMinutes(15)
                    }]
                };
                seedDb.Orders.Add(order);
                if (index < 2) badOrderIds.Add(index);
            }

            await seedDb.SaveChangesAsync();
            var seededOrders = await seedDb.Orders.AsNoTracking()
                .Where(order => order.UserId == userId)
                .OrderBy(order => order.Payments.Min(payment => payment.CreatedAt))
                .Select(order => order.Id)
                .ToListAsync();
            allOrderIds.AddRange(seededOrders);
            badOrderIds = seededOrders.Take(2).ToList();
            await transaction.CommitAsync();
        }

        try
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(guard.ConnectionString.ConnectionString));
            services.AddScoped<OrderLifecycleService>();
            await using var provider = services.BuildServiceProvider();
            var worker = new VnPayOrderExpiryWorker(
                provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<VnPayOrderExpiryWorker>.Instance);

            await worker.SweepOnceAsync(now, CancellationToken.None);

            await using var verifyDb = CreateContext(guard);
            var states = await verifyDb.Orders.AsNoTracking()
                .Where(order => allOrderIds.Contains(order.Id))
                .ToDictionaryAsync(order => order.Id, order => order.OrderStatus);
            Assert.Equal(2, badOrderIds.Count);
            Assert.All(badOrderIds, id => Assert.Equal(OrderStatus.PendingPayment, states[id]));
            Assert.Equal(103, states.Count(pair => pair.Value == OrderStatus.Cancelled));
        }
        finally
        {
            await using var cleanupDb = CreateContext(guard);
            await cleanupDb.Orders.Where(order => order.UserId == userId).ExecuteDeleteAsync();
            await cleanupDb.Coupons.Where(item => item.Id == coupon.Id).ExecuteDeleteAsync();
            await cleanupDb.Users.Where(user => user.Id == userId).ExecuteDeleteAsync();
        }
    }
    private static async Task<Microsoft.AspNetCore.Mvc.ActionResult<AdminOrderDetailDto>> AdminCancelAsync(
        CouponTestDatabaseGuard guard,
        int orderId,
        string expectedStatus,
        CancellationToken cancellationToken = default)
    {
        await using var db = CreateContext(guard);
        var controller = new AdminOrdersController(db, new OrderLifecycleService(db))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        return await controller.UpdateStatus(orderId, new UpdateOrderStatusRequest
        {
            ExpectedOrderStatus = expectedStatus,
            OrderStatus = "cancelled"
        }, cancellationToken);
    }

    private static async Task<OrderCancellationResult> CancelCodAsync(
        CouponTestDatabaseGuard guard,
        int orderId,
        string userId,
        CancellationToken cancellationToken)
    {
        await using var db = CreateContext(guard);
        return await new OrderLifecycleService(db).CancelCodOrderAsync(orderId, userId, cancellationToken);
    }

    private static async Task AssertReleasedResourcesAsync(
        CouponTestDatabaseGuard guard,
        Fixture fixture,
        OrderStatus orderStatus,
        int expectedStock,
        int expectedSoldCount,
        int expectedCouponUsage)
    {
        await using var db = CreateContext(guard);
        Assert.Equal(orderStatus, await db.Orders.Where(order => order.Id == fixture.OrderId)
            .Select(order => order.OrderStatus).SingleAsync());
        Assert.Equal(expectedStock, await db.ProductVariants.Where(variant => variant.Id == fixture.VariantId)
            .Select(variant => variant.StockQuantity).SingleAsync());
        Assert.Equal(expectedSoldCount, await db.FlashSaleItems.Where(item => item.Id == fixture.FlashSaleItemId)
            .Select(item => item.SoldCount).SingleAsync());
        Assert.Equal(expectedCouponUsage, await db.Coupons.Where(coupon => coupon.Id == fixture.CouponId)
            .Select(coupon => coupon.UsedCount).SingleAsync());
    }

    private static void AssertProblem(IActionResult result, int statusCode, string code)
    {
        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal(code, Assert.IsAssignableFrom<ProblemDetails>(response.Value).Extensions["code"]);
    }

    private static async Task<CouponTestDatabaseGuard> VerifiedGuardAsync()
    {
        var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        return guard;
    }

    private static DbContextOptions<AppDbContext> Options(CouponTestDatabaseGuard guard) =>
        new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(guard.ConnectionString.ConnectionString).Options;

    private static AppDbContext CreateContext(CouponTestDatabaseGuard guard) => new(Options(guard));

    private static async Task<Fixture> SeedAsync(
        CouponTestDatabaseGuard guard,
        PaymentMethod method,
        int quantity,
        int soldCount,
        bool withCoupon,
        TimeSpan? firstAttemptAge = null,
        TimeSpan? retryAge = null)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var userId = $"lifecycle-{suffix}";
        await using var db = CreateContext(guard);
        try
        {
            await db.Database.MigrateAsync();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var category = new Category { Name = $"Lifecycle {suffix}", Slug = $"lifecycle-{suffix}" };
            var brand = new Brand { Name = $"Lifecycle {suffix}", Slug = $"lifecycle-{suffix}" };
            var product = new Product
            {
                Name = $"Lifecycle {suffix}", Slug = $"lifecycle-{suffix}", Category = category, Brand = brand
            };
            var variant = new ProductVariant
            {
                Product = product, Name = "Variant", Sku = $"LIFECYCLE-{suffix}", Price = 1000, StockQuantity = 5
            };
            var user = new AppUser
            {
                Id = userId, UserName = userId, NormalizedUserName = userId.ToUpperInvariant(),
                Email = $"{suffix}@lifecycle.test", NormalizedEmail = $"{suffix}@LIFECYCLE.TEST",
                FullName = "Lifecycle Test", SecurityStamp = Guid.NewGuid().ToString(),
                ConcurrencyStamp = Guid.NewGuid().ToString()
            };
            var coupon = withCoupon ? new Coupon
            {
                Code = $"LIFECYCLE{suffix[..20]}", DiscountType = DiscountType.FixedAmount,
                DiscountValue = 100, MinOrderAmount = 0, StartsAt = DateTime.UtcNow.AddDays(-1),
                EndsAt = DateTime.UtcNow.AddDays(1), UsageLimit = 10, UsedCount = 1
            } : null;
            var sale = new FlashSale
            {
                Name = $"Lifecycle {suffix}", StartsAt = DateTime.UtcNow.AddHours(-1),
                EndsAt = DateTime.UtcNow.AddHours(1), IsActive = true,
                Items = [new FlashSaleItem { ProductVariant = variant, SalePrice = 800, Quantity = 10, SoldCount = soldCount }]
            };
            db.Users.Add(user);
            if (coupon is not null) db.Coupons.Add(coupon);
            db.FlashSales.Add(sale);
            await db.SaveChangesAsync();
            var saleItem = sale.Items.Single();
            var order = new Order
            {
                OrderNumber = $"L{suffix[..18]}".ToUpperInvariant(), UserId = userId,
                RecipientName = "Lifecycle", Phone = "0900000000", AddressLine = "Test", PaymentMethod = method,
                OrderStatus = method == PaymentMethod.Cod ? OrderStatus.PendingConfirmation : OrderStatus.PendingPayment,
                PaymentStatus = PaymentStatus.Unpaid, Subtotal = quantity * 800, CouponId = coupon?.Id,
                CouponCode = coupon?.Code, DiscountAmount = coupon is null ? 0 : 100,
                TotalAmount = quantity * 800 - (coupon is null ? 0 : 100),
                Items = [new OrderItem { ProductId = product.Id, VariantId = variant.Id, ProductName = product.Name,
                    VariantName = variant.Name, UnitPrice = 800, Quantity = quantity, LineTotal = quantity * 800,
                    FlashSaleItemId = saleItem.Id }]
            };
            if (method == PaymentMethod.VnPay)
            {
                var firstCreated = DateTime.UtcNow.Subtract(firstAttemptAge ?? TimeSpan.FromMinutes(1));
                order.Payments.Add(new Payment
                {
                    Provider = "vnpay", Status = PaymentAttemptStatus.Expired, Amount = order.TotalAmount,
                    TxnRef = $"{suffix[..28]}A", CreatedAt = firstCreated,
                    ExpiresAt = firstCreated.AddMinutes(15)
                });
                if (retryAge.HasValue)
                {
                    var retryCreated = DateTime.UtcNow.Subtract(retryAge.Value);
                    order.Payments.Add(new Payment
                    {
                        Provider = "vnpay", Status = PaymentAttemptStatus.Pending, Amount = order.TotalAmount,
                        TxnRef = $"{suffix[..28]}B", CreatedAt = retryCreated,
                        ExpiresAt = retryCreated.AddMinutes(15), PaymentUrl = "https://example.test/retry"
                    });
                }
            }
            db.Orders.Add(order);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return new Fixture(userId, userId, category.Id, brand.Id, product.Id, variant.Id, sale.Id,
                saleItem.Id, coupon?.Id ?? 0, order.Id);
        }
        catch (Exception seedException)
        {
            try
            {
                await CleanupPartialSeedAsync(guard, userId, suffix);
            }
            catch (Exception cleanupException)
            {
                var failures = new List<Exception> { seedException };
                if (cleanupException is AggregateException aggregateCleanupException)
                    failures.AddRange(aggregateCleanupException.Flatten().InnerExceptions);
                else
                    failures.Add(cleanupException);
                throw new AggregateException("Lifecycle fixture seed and cleanup both failed.", failures);
            }

            throw;
        }
    }

    private static async Task CleanupPartialSeedAsync(
        CouponTestDatabaseGuard guard, string userId, string suffix)
    {
        var couponCode = $"LIFECYCLE{suffix[..20]}";
        var flashSaleName = $"Lifecycle {suffix}";
        var entitySlug = $"lifecycle-{suffix}";
        await using var db = CreateContext(guard);
        var orderIds = db.Orders.Where(order => order.UserId == userId).Select(order => order.Id);

        await RunCleanupStepsAsync(
        [
            () => db.CancelledOrderPaymentReconciliations
                .Where(item => orderIds.Contains(item.OrderId)).ExecuteDeleteAsync(),
            () => db.PaymentReconciliationCases
                .Where(item => orderIds.Contains(item.OrderId)).ExecuteDeleteAsync(),
            () => db.Orders.Where(order => order.UserId == userId).ExecuteDeleteAsync(),
            () => db.FlashSales.Where(sale => sale.Name == flashSaleName).ExecuteDeleteAsync(),
            () => db.Coupons.Where(coupon => coupon.Code == couponCode).ExecuteDeleteAsync(),
            () => db.Products.Where(product => product.Slug == entitySlug).ExecuteDeleteAsync(),
            () => db.Brands.Where(brand => brand.Slug == entitySlug).ExecuteDeleteAsync(),
            () => db.Categories.Where(category => category.Slug == entitySlug).ExecuteDeleteAsync(),
            () => db.Users.Where(user => user.Id == userId).ExecuteDeleteAsync()
        ]);
    }

    private static async Task CleanupAsync(CouponTestDatabaseGuard guard, Fixture fixture)
    {
        await using var db = CreateContext(guard);
        var cleanupSteps = new List<Func<Task>>
        {
            () => db.CancelledOrderPaymentReconciliations
                .Where(item => item.OrderId == fixture.OrderId).ExecuteDeleteAsync(),
            () => db.PaymentReconciliationCases
                .Where(item => item.OrderId == fixture.OrderId).ExecuteDeleteAsync(),
            () => db.Orders.Where(order => order.Id == fixture.OrderId).ExecuteDeleteAsync(),
            () => db.FlashSales.Where(sale => sale.Id == fixture.FlashSaleId).ExecuteDeleteAsync()
        };
        if (fixture.CouponId != 0)
            cleanupSteps.Add(() => db.Coupons.Where(coupon => coupon.Id == fixture.CouponId).ExecuteDeleteAsync());
        cleanupSteps.Add(() => db.Products.Where(product => product.Id == fixture.ProductId).ExecuteDeleteAsync());
        cleanupSteps.Add(() => db.Brands.Where(brand => brand.Id == fixture.BrandId).ExecuteDeleteAsync());
        cleanupSteps.Add(() => db.Categories.Where(category => category.Id == fixture.CategoryId).ExecuteDeleteAsync());
        cleanupSteps.Add(() => db.Users.Where(user => user.Id == fixture.UserId).ExecuteDeleteAsync());

        await RunCleanupStepsAsync(cleanupSteps);
    }

    private static async Task RunCleanupStepsAsync(IEnumerable<Func<Task>> cleanupSteps)
    {
        var cleanupErrors = new List<Exception>();
        foreach (var cleanupStep in cleanupSteps)
        {
            try
            {
                await cleanupStep();
            }
            catch (Exception exception)
            {
                cleanupErrors.Add(exception);
            }
        }

        if (cleanupErrors.Count > 0)
            throw new AggregateException("One or more lifecycle fixture cleanup steps failed.", cleanupErrors);
    }
    private sealed record Fixture(string UserId, string Prefix, int CategoryId, int BrandId, int ProductId,
        int VariantId, int FlashSaleId, int FlashSaleItemId, int CouponId, int OrderId);
}
