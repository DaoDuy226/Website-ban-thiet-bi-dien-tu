using System.Text.Json;
using System.Data.Common;
using ElectronicsStore.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[AttributeUsage(AttributeTargets.Method)]
public sealed class CatalogSqlServerTheoryAttribute : TheoryAttribute
{
    public CatalogSqlServerTheoryAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CATALOG_TEST_CONNECTION_STRING")))
            Skip = "Requires an isolated ElectronicsStore_CatalogTests database via CATALOG_TEST_CONNECTION_STRING.";
    }
}
[Collection(CatalogSqlServerCollection.Name)]
public sealed class CatalogSeederSqlIntegrationTests
{
    [CatalogSqlServerFact]
    public async Task FirstRunAddsThirtyProductsAndSixtyThreeVariantsAndSecondRunIsIdempotent()
    {
        var guard = await VerifiedGuardAsync();
        var suffix = Guid.NewGuid().ToString("N");
        var productSlugs = Enumerable.Range(0, 30).Select(index => $"catalog-test-{suffix}-{index:D2}").ToArray();
        var json = CreateCatalogJson(suffix, productSlugs);
        try
        {
            await using var db = CreateContext(guard);
            Assert.Empty(await db.Products.AsNoTracking()
                .Where(product => productSlugs.Contains(product.Slug)).ToListAsync());

            var seeder = new CatalogSeeder(db);
            var first = await seeder.SeedJsonAsync(json);
            Assert.Equal(30, first.ProductsAdded);
            Assert.Equal(63, first.VariantsAdded);
            Assert.Equal(0, first.ProductsSkipped);

            var beforeProducts = await db.Products.AsNoTracking()
                .Where(product => productSlugs.Contains(product.Slug))
                .OrderBy(product => product.Slug)
                .Select(product => new { product.Slug, product.Name, product.ShortDescription, product.Description })
                .ToListAsync();
            var beforeVariants = await db.ProductVariants.AsNoTracking()
                .Where(variant => productSlugs.Contains(variant.Product.Slug))
                .OrderBy(variant => variant.Sku)
                .Select(variant => new { variant.Sku, variant.Name, variant.Price, variant.StockQuantity })
                .ToListAsync();
            Assert.Equal(30, beforeProducts.Count);
            Assert.Equal(63, beforeVariants.Count);

            var second = await seeder.SeedJsonAsync(json);
            Assert.Equal(0, second.ProductsAdded);
            Assert.Equal(0, second.VariantsAdded);
            Assert.Equal(30, second.ProductsSkipped);
            Assert.Equal(beforeProducts, await db.Products.AsNoTracking()
                .Where(product => productSlugs.Contains(product.Slug))
                .OrderBy(product => product.Slug)
                .Select(product => new { product.Slug, product.Name, product.ShortDescription, product.Description })
                .ToListAsync());
            Assert.Equal(beforeVariants, await db.ProductVariants.AsNoTracking()
                .Where(variant => productSlugs.Contains(variant.Product.Slug))
                .OrderBy(variant => variant.Sku)
                .Select(variant => new { variant.Sku, variant.Name, variant.Price, variant.StockQuantity })
                .ToListAsync());
        }
        finally
        {
            await CleanupAsync(guard, productSlugs);
        }
    }

    [CatalogSqlServerFact]
    public async Task DatabaseFailureAfterProductInsertsRollsBackAllSeedProducts()
    {
        var guard = await VerifiedGuardAsync();
        var suffix = Guid.NewGuid().ToString("N");
        var firstSlug = $"catalog-rollback-{suffix}-first";
        var secondSlug = $"catalog-rollback-{suffix}-second";
        var json = JsonSerializer.Serialize(new
        {
            categories = new[] { new { name = "Phones", slug = "dien-thoai" } },
            brands = new[] { new { name = "Apple", slug = "apple" } },
            products = new object[]
            {
                CreateProduct("Valid first product", firstSlug, $"CR-{suffix[..10]}-1"),
                CreateProduct("Valid second product", secondSlug, $"CR-{suffix[..10]}-2",
                    variants: [CreateVariant($"CR-{suffix[..10]}-2", new string('X', 151))])
            }
        });
        var slugs = new[] { firstSlug, secondSlug };
        var insertObserver = new ProductInsertObserver();
        try
        {
            await using var db = CreateContext(guard, insertObserver, maxBatchSize: 1);
            await Assert.ThrowsAsync<DbUpdateException>(() => new CatalogSeeder(db).SeedJsonAsync(json));
            Assert.True(insertObserver.SuccessfulProductInsertCommands >= 2,
                "Expected the Product INSERT commands to succeed before the invalid ProductVariant caused SaveChanges to fail.");

            await using var verifyDb = CreateContext(guard);
            Assert.Empty(await verifyDb.Products.AsNoTracking().Where(product => slugs.Contains(product.Slug)).ToListAsync());
        }
        finally
        {
            await CleanupAsync(guard, slugs);
        }
    }

    [CatalogSqlServerTheory]
    [InlineData("category")]
    [InlineData("brand")]
    public async Task MissingCategoryOrBrandReferenceFailsBeforeSaveChanges(string missingReference)
    {
        var guard = await VerifiedGuardAsync();
        var suffix = Guid.NewGuid().ToString("N");
        var firstSlug = $"catalog-reference-{suffix}-first";
        var secondSlug = $"catalog-reference-{suffix}-second";
        var missingCategory = missingReference == "category" ? $"missing-category-{suffix}" : "dien-thoai";
        var missingBrand = missingReference == "brand" ? $"missing-brand-{suffix}" : "apple";
        var json = JsonSerializer.Serialize(new
        {
            categories = new[] { new { name = "Phones", slug = "dien-thoai" } },
            brands = new[] { new { name = "Apple", slug = "apple" } },
            products = new object[]
            {
                CreateProduct("Valid first product", firstSlug, $"CR-{suffix[..10]}-1"),
                CreateProduct("Missing reference product", secondSlug, $"CR-{suffix[..10]}-2", missingCategory, missingBrand)
            }
        });
        var slugs = new[] { firstSlug, secondSlug };
        try
        {
            await using var db = CreateContext(guard);
            await Assert.ThrowsAsync<InvalidDataException>(() => new CatalogSeeder(db).SeedJsonAsync(json));
            Assert.Empty(await db.Products.AsNoTracking().Where(product => slugs.Contains(product.Slug)).ToListAsync());
        }
        finally
        {
            await CleanupAsync(guard, slugs);
        }
    }

    [CatalogSqlServerFact]
    public async Task ExistingProductIsSkippedButItsSkuConflictWithAnotherProductIsRejected()
    {
        var guard = await VerifiedGuardAsync();
        var suffix = Guid.NewGuid().ToString("N");
        var existingProductSlug = $"catalog-existing-{suffix}";
        var skuOwnerSlug = $"catalog-sku-owner-{suffix}";
        var conflictingSku = $"CS-{suffix[..20]}";
        var fixtureSlugs = new[] { existingProductSlug, skuOwnerSlug };
        try
        {
            await using (var db = CreateContext(guard))
            {
                var category = await db.Categories.SingleAsync(item => item.Slug == "dien-thoai");
                var brand = await db.Brands.SingleAsync(item => item.Slug == "apple");
                db.Products.AddRange(
                    new ElectronicsStore.Api.Entities.Product
                    {
                        Name = "Existing fixture product",
                        Slug = existingProductSlug,
                        CategoryId = category.Id,
                        BrandId = brand.Id,
                        Specifications = "{}"
                    },
                    new ElectronicsStore.Api.Entities.Product
                    {
                        Name = "SKU owner fixture product",
                        Slug = skuOwnerSlug,
                        CategoryId = category.Id,
                        BrandId = brand.Id,
                        Specifications = "{}",
                        Variants =
                        [
                            new ElectronicsStore.Api.Entities.ProductVariant
                            {
                                Name = "Fixture variant",
                                Sku = conflictingSku,
                                Price = 100,
                                StockQuantity = 1
                            }
                        ]
                    });
                await db.SaveChangesAsync();
            }

            var json = JsonSerializer.Serialize(new
            {
                categories = new[] { new { name = "Phones", slug = "dien-thoai" } },
                brands = new[] { new { name = "Apple", slug = "apple" } },
                products = new[] { CreateProduct("Existing fixture product", existingProductSlug, conflictingSku) }
            });
            await using var seedDb = CreateContext(guard);
            var exception = await Assert.ThrowsAsync<InvalidDataException>(
                () => new CatalogSeeder(seedDb).SeedJsonAsync(json));
            Assert.Contains(conflictingSku, exception.Message, StringComparison.Ordinal);
            Assert.Contains(skuOwnerSlug, exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            await CleanupAsync(guard, fixtureSlugs);
        }
    }

    private static async Task<CatalogTestDatabaseGuard> VerifiedGuardAsync()
    {
        var guard = CatalogTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        return guard;
    }

    private static AppDbContext CreateContext(
        CatalogTestDatabaseGuard guard, DbCommandInterceptor? interceptor = null, int? maxBatchSize = null)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(guard.ConnectionString.ConnectionString, sql =>
            {
                sql.CommandTimeout(30);
                if (maxBatchSize.HasValue)
                    sql.MaxBatchSize(maxBatchSize.Value);
            });
        if (interceptor is not null)
            optionsBuilder.AddInterceptors(interceptor);
        return new AppDbContext(optionsBuilder.Options);
    }

    private static string CreateCatalogJson(string suffix, IReadOnlyList<string> productSlugs)
    {
        var products = new List<object>(productSlugs.Count);
        for (var productIndex = 0; productIndex < productSlugs.Count; productIndex++)
        {
            var variantCount = productIndex < 3 ? 3 : 2;
            var variants = Enumerable.Range(0, variantCount)
                .Select(variantIndex => CreateVariant(
                    $"CT-{suffix[..10]}-{productIndex:D2}-{variantIndex:D2}"))
                .ToArray();
            products.Add(CreateProduct($"Catalog test product {productIndex:D2}", productSlugs[productIndex],
                $"unused-{productIndex:D2}", variants: variants));
        }

        return JsonSerializer.Serialize(new
        {
            categories = new[] { new { name = "Phones", slug = "dien-thoai" } },
            brands = new[] { new { name = "Apple", slug = "apple" } },
            products
        });
    }

    private static object CreateProduct(
        string name, string slug, string sku, string categorySlug = "dien-thoai", string brandSlug = "apple",
        object[]? variants = null) => new
    {
        name,
        slug,
        categorySlug,
        brandSlug,
        shortDescription = "Catalog seeder SQL test",
        description = "Unique catalog seeder integration fixture",
        specifications = new { source = "test" },
        images = Array.Empty<object>(),
        variants = variants ?? [CreateVariant(sku)]
    };

    private static object CreateVariant(string sku, string name = "Test variant") => new
    {
        name,
        sku,
        color = "Black",
        storage = (string?)null,
        price = 100,
        originalPrice = (long?)null,
        stockQuantity = 1,
        imageUrl = (string?)null
    };

    private static async Task CleanupAsync(CatalogTestDatabaseGuard guard, IReadOnlyCollection<string> productSlugs)
    {
        await using var db = CreateContext(guard);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var productIds = await db.Products.AsNoTracking()
            .Where(product => productSlugs.Contains(product.Slug))
            .Select(product => product.Id)
            .ToArrayAsync();
        if (productIds.Length > 0)
        {
            await db.ProductImages.Where(image => productIds.Contains(image.ProductId)).ExecuteDeleteAsync();
            await db.ProductVariants.Where(variant => productIds.Contains(variant.ProductId)).ExecuteDeleteAsync();
            await db.Products.Where(product => productIds.Contains(product.Id)).ExecuteDeleteAsync();
        }
        await transaction.CommitAsync();
    }

    private sealed class ProductInsertObserver : DbCommandInterceptor
    {
        private int _successfulProductInsertCommands;

        public int SuccessfulProductInsertCommands => Volatile.Read(ref _successfulProductInsertCommands);

        public override ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO [Products]", StringComparison.OrdinalIgnoreCase))
                Interlocked.Increment(ref _successfulProductInsertCommands);
            return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
        }
    }
}
