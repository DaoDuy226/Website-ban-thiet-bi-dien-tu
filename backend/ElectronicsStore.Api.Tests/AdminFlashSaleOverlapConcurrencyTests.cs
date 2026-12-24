using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Marketing;
using ElectronicsStore.Api.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[Collection(CouponSqlServerCollection.Name)]
public sealed class AdminFlashSaleOverlapConcurrencyTests
{
    [CouponSqlServerFact]
    public async Task ConcurrentCreateAllowsOnlyOneOverlappingActiveFlashSale()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = NewFixture();
        var startsAt = DateTime.UtcNow.AddHours(1);
        var endsAt = startsAt.AddHours(2);
        var firstName = fixture.NamePrefix + "-create-a";
        var secondName = fixture.NamePrefix + "-create-b";
        fixture.SaleNames.AddRange([firstName, secondName]);

        try
        {
            await SeedCatalogAsync(guard, fixture);
            var results = await RunConcurrentlyAsync(
                () => CreateAsync(guard, fixture, firstName, startsAt, endsAt),
                () => CreateAsync(guard, fixture, secondName, startsAt, endsAt));

            AssertSingleSuccessAndOverlapConflict(results);
            await using var verify = new AppDbContext(TestOptions(guard));
            var overlappingSales = await verify.FlashSaleItems.AsNoTracking()
                .Where(item => item.ProductVariantId == fixture.VariantId
                               && item.FlashSale.IsActive
                               && item.FlashSale.StartsAt < endsAt
                               && startsAt < item.FlashSale.EndsAt)
                .Select(item => item.FlashSaleId)
                .Distinct()
                .CountAsync();
            Assert.Equal(1, overlappingSales);
            Assert.Equal(1, await verify.FlashSales.CountAsync(sale => fixture.SaleNames.Contains(sale.Name)));
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [CouponSqlServerFact]
    public async Task ConcurrentSetActiveAllowsOnlyOneOverlappingCampaignToActivate()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = NewFixture();
        var startsAt = DateTime.UtcNow.AddHours(1);
        var endsAt = startsAt.AddHours(2);
        var firstName = fixture.NamePrefix + "-activate-a";
        var secondName = fixture.NamePrefix + "-activate-b";
        fixture.SaleNames.AddRange([firstName, secondName]);

        try
        {
            await SeedCatalogAsync(guard, fixture);
            var ids = await SeedSalesAsync(guard, fixture,
            [
                SaleSeed(firstName, startsAt, endsAt, isActive: false, includeVariant: true),
                SaleSeed(secondName, startsAt, endsAt, isActive: false, includeVariant: true)
            ]);

            var results = await RunConcurrentlyAsync(
                () => SetActiveAsync(guard, ids[0], true),
                () => SetActiveAsync(guard, ids[1], true));

            AssertSingleSuccessAndOverlapConflict(results);
            await using var verify = new AppDbContext(TestOptions(guard));
            var activeOverlappingSales = await verify.FlashSaleItems.AsNoTracking()
                .Where(item => item.ProductVariantId == fixture.VariantId
                               && item.FlashSale.IsActive
                               && item.FlashSale.StartsAt < endsAt
                               && startsAt < item.FlashSale.EndsAt)
                .Select(item => item.FlashSaleId)
                .Distinct()
                .CountAsync();
            Assert.Equal(1, activeOverlappingSales);
            Assert.Equal(1, await verify.FlashSales.CountAsync(sale =>
                fixture.SaleNames.Contains(sale.Name) && sale.IsActive));
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [CouponSqlServerFact]
    public async Task ConcurrentUpsertItemsAndCreateCannotBothAddTheSameOverlappingVariant()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = NewFixture();
        var startsAt = DateTime.UtcNow.AddHours(1);
        var endsAt = startsAt.AddHours(2);
        var existingName = fixture.NamePrefix + "-upsert-existing";
        var createdName = fixture.NamePrefix + "-upsert-create";
        fixture.SaleNames.AddRange([existingName, createdName]);

        try
        {
            await SeedCatalogAsync(guard, fixture);
            var ids = await SeedSalesAsync(guard, fixture,
            [
                SaleSeed(existingName, startsAt, endsAt, isActive: true, includeVariant: false)
            ]);

            var results = await RunConcurrentlyAsync(
                () => UpsertAsync(guard, ids[0], fixture.VariantId),
                () => CreateAsync(guard, fixture, createdName, startsAt, endsAt));

            AssertSingleSuccessAndOverlapConflict(results);
            await using var verify = new AppDbContext(TestOptions(guard));
            var overlappingItemCount = await verify.FlashSaleItems.AsNoTracking()
                .CountAsync(item => item.ProductVariantId == fixture.VariantId
                                    && fixture.SaleNames.Contains(item.FlashSale.Name)
                                    && item.FlashSale.IsActive
                                    && item.FlashSale.StartsAt < endsAt
                                    && startsAt < item.FlashSale.EndsAt);
            Assert.Equal(1, overlappingItemCount);
            Assert.Equal(1, await verify.FlashSales.CountAsync(sale => fixture.SaleNames.Contains(sale.Name)
                                                                        && sale.Items.Any(item => item.ProductVariantId == fixture.VariantId)));
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [CouponSqlServerFact]
    public async Task ConcurrentUpdateOfTimeWindowsAllowsOnlyOneOverlappingChange()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = NewFixture();
        var originalStartsAt = DateTime.UtcNow.AddHours(1);
        var targetStartsAt = originalStartsAt.AddHours(5);
        var targetEndsAt = targetStartsAt.AddHours(2);
        var firstName = fixture.NamePrefix + "-update-a";
        var secondName = fixture.NamePrefix + "-update-b";
        fixture.SaleNames.AddRange([firstName, secondName]);

        try
        {
            await SeedCatalogAsync(guard, fixture);
            var ids = await SeedSalesAsync(guard, fixture,
            [
                SaleSeed(firstName, originalStartsAt, originalStartsAt.AddHours(1), isActive: true, includeVariant: true),
                SaleSeed(secondName, originalStartsAt.AddHours(2), originalStartsAt.AddHours(3), isActive: true, includeVariant: true)
            ]);

            var results = await RunConcurrentlyAsync(
                () => UpdateAsync(guard, ids[0], firstName, targetStartsAt, targetEndsAt),
                () => UpdateAsync(guard, ids[1], secondName, targetStartsAt, targetEndsAt));

            AssertSingleSuccessAndOverlapConflict(results);
            await using var verify = new AppDbContext(TestOptions(guard));
            var changedToTarget = await verify.FlashSales.AsNoTracking()
                .CountAsync(sale => fixture.SaleNames.Contains(sale.Name)
                                    && sale.IsActive
                                    && sale.StartsAt == targetStartsAt
                                    && sale.EndsAt == targetEndsAt);
            Assert.Equal(1, changedToTarget);
            var overlappingSales = await verify.FlashSaleItems.AsNoTracking()
                .Where(item => item.ProductVariantId == fixture.VariantId
                               && item.FlashSale.IsActive
                               && item.FlashSale.StartsAt < targetEndsAt
                               && targetStartsAt < item.FlashSale.EndsAt)
                .Select(item => item.FlashSaleId)
                .Distinct()
                .CountAsync();
            Assert.Equal(1, overlappingSales);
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

    private static Fixture NewFixture()
    {
        var suffix = Guid.NewGuid().ToString("N");
        return new Fixture
        {
            CategorySlug = $"overlap-cat-{suffix}",
            BrandSlug = $"overlap-brand-{suffix}",
            ProductSlug = $"overlap-product-{suffix}",
            Sku = $"OV-{suffix[..20]}",
            NamePrefix = $"overlap-{suffix}"
        };
    }

    private static async Task SeedCatalogAsync(CouponTestDatabaseGuard guard, Fixture fixture)
    {
        var category = new Category { Name = "Overlap test category", Slug = fixture.CategorySlug };
        var brand = new Brand { Name = "Overlap test brand", Slug = fixture.BrandSlug };
        var product = new Product
        {
            Name = "Overlap test product",
            Slug = fixture.ProductSlug,
            Category = category,
            Brand = brand,
            IsActive = true
        };
        var variant = new ProductVariant
        {
            Name = "Overlap test variant",
            Sku = fixture.Sku,
            Price = 1000,
            StockQuantity = 10,
            IsActive = true,
            Product = product
        };

        await using var db = new AppDbContext(TestOptions(guard));
        db.AddRange(category, brand, product, variant);
        await db.SaveChangesAsync();
        fixture.VariantId = variant.Id;
    }

    private static SaleSeedData SaleSeed(
        string name,
        DateTime startsAt,
        DateTime endsAt,
        bool isActive,
        bool includeVariant) => new(name, startsAt, endsAt, isActive, includeVariant);

    private static async Task<int[]> SeedSalesAsync(
        CouponTestDatabaseGuard guard,
        Fixture fixture,
        IReadOnlyList<SaleSeedData> sales)
    {
        await using var db = new AppDbContext(TestOptions(guard));
        foreach (var seed in sales)
        {
            var sale = new FlashSale
            {
                Name = seed.Name,
                StartsAt = seed.StartsAt,
                EndsAt = seed.EndsAt,
                IsActive = seed.IsActive
            };
            if (seed.IncludeVariant)
            {
                sale.Items.Add(new FlashSaleItem
                {
                    ProductVariantId = fixture.VariantId,
                    SalePrice = 700,
                    Quantity = 5
                });
            }
            db.FlashSales.Add(sale);
        }

        await db.SaveChangesAsync();
        return await db.FlashSales.AsNoTracking()
            .Where(sale => fixture.SaleNames.Contains(sale.Name))
            .OrderBy(sale => sale.Name)
            .Select(sale => sale.Id)
            .ToArrayAsync();
    }

    private static Task<IActionResult> CreateAsync(
        CouponTestDatabaseGuard guard,
        Fixture fixture,
        string name,
        DateTime startsAt,
        DateTime endsAt) => WithControllerAsync(guard, controller => controller.Create(
        new CreateFlashSaleRequest
        {
            Name = name,
            StartsAt = new DateTimeOffset(startsAt),
            EndsAt = new DateTimeOffset(endsAt),
            IsActive = true,
            Items = [new FlashSaleItemInput { VariantId = fixture.VariantId, SalePrice = 700, Quantity = 5 }]
        }, CancellationToken.None));

    private static Task<IActionResult> SetActiveAsync(
        CouponTestDatabaseGuard guard,
        int saleId,
        bool isActive) => WithControllerAsync(guard, controller => controller.SetActive(
        saleId, new SetFlashSaleActiveRequest { IsActive = isActive }, CancellationToken.None));

    private static Task<IActionResult> UpsertAsync(
        CouponTestDatabaseGuard guard,
        int saleId,
        int variantId) => WithControllerAsync(guard, controller => controller.UpsertItems(
        saleId,
        new UpsertFlashSaleItemsRequest
        {
            Items = [new FlashSaleItemInput { VariantId = variantId, SalePrice = 700, Quantity = 5 }]
        },
        CancellationToken.None));

    private static Task<IActionResult> UpdateAsync(
        CouponTestDatabaseGuard guard,
        int saleId,
        string name,
        DateTime startsAt,
        DateTime endsAt) => WithControllerAsync(guard, controller => controller.Update(
        saleId,
        new UpdateFlashSaleRequest
        {
            Name = name,
            StartsAt = new DateTimeOffset(startsAt),
            EndsAt = new DateTimeOffset(endsAt),
            IsActive = true
        },
        CancellationToken.None));

    private static async Task<IActionResult> WithControllerAsync(
        CouponTestDatabaseGuard guard,
        Func<AdminFlashSalesController, Task<IActionResult>> operation)
    {
        await using var db = new AppDbContext(TestOptions(guard));
        var controller = new AdminFlashSalesController(db)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        return await operation(controller);
    }

    private static async Task<IActionResult[]> RunConcurrentlyAsync(
        Func<Task<IActionResult>> first,
        Func<Task<IActionResult>> second)
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var readyCount = 0;

        async Task<IActionResult> RunAsync(Func<Task<IActionResult>> operation)
        {
            if (Interlocked.Increment(ref readyCount) == 2)
                ready.TrySetResult();
            await start.Task.WaitAsync(TimeSpan.FromSeconds(10));
            return await operation();
        }

        var firstTask = RunAsync(first);
        var secondTask = RunAsync(second);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
        start.TrySetResult();
        return await Task.WhenAll(firstTask, secondTask).WaitAsync(TimeSpan.FromSeconds(45));
    }

    private static void AssertSingleSuccessAndOverlapConflict(IEnumerable<IActionResult> results)
    {
        var materialized = results.ToArray();
        Assert.Equal(1, materialized.Count(IsSuccess));
        var conflict = Assert.Single(materialized, result => !IsSuccess(result));
        var response = Assert.IsType<ObjectResult>(conflict);
        Assert.Equal(StatusCodes.Status409Conflict, response.StatusCode);
        Assert.Equal("FLASH_SALE_OVERLAP",
            Assert.IsAssignableFrom<ProblemDetails>(response.Value).Extensions["code"]);
    }

    private static bool IsSuccess(IActionResult result) => result switch
    {
        ObjectResult { StatusCode: StatusCodes.Status201Created or StatusCodes.Status200OK } => true,
        _ => false
    };

    private static async Task CleanupAsync(CouponTestDatabaseGuard guard, Fixture fixture)
    {
        await using var db = new AppDbContext(TestOptions(guard));
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.FlashSales.Where(sale => fixture.SaleNames.Contains(sale.Name)).ExecuteDeleteAsync();
        await db.Products.Where(product => product.Slug == fixture.ProductSlug).ExecuteDeleteAsync();
        await db.Brands.Where(brand => brand.Slug == fixture.BrandSlug).ExecuteDeleteAsync();
        await db.Categories.Where(category => category.Slug == fixture.CategorySlug).ExecuteDeleteAsync();
        await transaction.CommitAsync();
    }

    private static DbContextOptions<AppDbContext> TestOptions(CouponTestDatabaseGuard guard) =>
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(guard.ConnectionString.ConnectionString, sql => sql.CommandTimeout(20))
            .Options;

    private sealed class Fixture
    {
        public required string CategorySlug { get; init; }
        public required string BrandSlug { get; init; }
        public required string ProductSlug { get; init; }
        public required string Sku { get; init; }
        public required string NamePrefix { get; init; }
        public List<string> SaleNames { get; } = [];
        public int VariantId { get; set; }
    }

    private sealed record SaleSeedData(
        string Name,
        DateTime StartsAt,
        DateTime EndsAt,
        bool IsActive,
        bool IncludeVariant);
}
