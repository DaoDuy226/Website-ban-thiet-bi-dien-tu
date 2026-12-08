using System.Text.Json;
using ElectronicsStore.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Data;

/// <summary>Loads the demo catalog JSON without modifying existing products.</summary>
public sealed class CatalogSeeder(AppDbContext dbContext)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<CatalogSeedResult> SeedAsync(CancellationToken cancellationToken = default)
    {
        var seedPath = Path.Combine(AppContext.BaseDirectory, "SeedData", "seed-data.json");
        if (!File.Exists(seedPath))
        {
            throw new FileNotFoundException($"Catalog seed file was not found: {seedPath}", seedPath);
        }

        var json = await File.ReadAllTextAsync(seedPath, cancellationToken);
        var seedData = JsonSerializer.Deserialize<SeedDataDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("Catalog seed file contains an empty JSON document.");

        ValidateSeedData(seedData);
        var products = seedData.Products!;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var categorySlugs = products
                .Select(product => product.CategorySlug!)
                .Distinct(StringComparer.Ordinal)
                .ToHashSet(StringComparer.Ordinal);
            var brandSlugs = products
                .Select(product => product.BrandSlug!)
                .Distinct(StringComparer.Ordinal)
                .ToHashSet(StringComparer.Ordinal);

            var categories = await dbContext.Categories
                .Where(category => categorySlugs.Contains(category.Slug))
                .ToListAsync(cancellationToken);
            var brands = await dbContext.Brands
                .Where(brand => brandSlugs.Contains(brand.Slug))
                .ToListAsync(cancellationToken);
            var categoriesBySlug = categories.ToDictionary(category => category.Slug, StringComparer.Ordinal);
            var brandsBySlug = brands.ToDictionary(brand => brand.Slug, StringComparer.Ordinal);

            var seedSkus = products
                .SelectMany(product => product.Variants!)
                .Select(variant => variant.Sku!)
                .ToHashSet(StringComparer.Ordinal);
            var existingSeedSkus = await dbContext.ProductVariants
                .Where(variant => seedSkus.Contains(variant.Sku))
                .Select(variant => new { variant.Sku, ProductSlug = variant.Product.Slug })
                .ToDictionaryAsync(variant => variant.Sku, variant => variant.ProductSlug, StringComparer.Ordinal, cancellationToken);

            var result = new CatalogSeedResult();
            foreach (var productSeed in products)
            {
                if (await dbContext.Products.AnyAsync(product => product.Slug == productSeed.Slug, cancellationToken))
                {
                    result.ProductsSkipped++;
                    continue;
                }

                if (!categoriesBySlug.TryGetValue(productSeed.CategorySlug!, out var category))
                {
                    throw new InvalidDataException(
                        $"Category slug '{productSeed.CategorySlug}' for product '{productSeed.Slug}' was not found.");
                }

                if (!brandsBySlug.TryGetValue(productSeed.BrandSlug!, out var brand))
                {
                    throw new InvalidDataException(
                        $"Brand slug '{productSeed.BrandSlug}' for product '{productSeed.Slug}' was not found.");
                }

                var variants = new List<ProductVariant>();
                foreach (var variantSeed in productSeed.Variants!)
                {
                    if (existingSeedSkus.TryGetValue(variantSeed.Sku!, out var existingProductSlug))
                    {
                        throw new InvalidDataException(
                            $"SKU '{variantSeed.Sku}' for product '{productSeed.Slug}' is already used by product '{existingProductSlug}'.");
                    }

                    existingSeedSkus.Add(variantSeed.Sku!, productSeed.Slug!);
                    variants.Add(new ProductVariant
                    {
                        Name = variantSeed.Name!,
                        Sku = variantSeed.Sku!,
                        Color = variantSeed.Color,
                        Storage = variantSeed.Storage,
                        Price = variantSeed.Price,
                        OriginalPrice = variantSeed.OriginalPrice,
                        StockQuantity = variantSeed.StockQuantity,
                        ImageUrl = variantSeed.ImageUrl
                    });
                }

                var product = new Product
                {
                    Name = productSeed.Name!,
                    Slug = productSeed.Slug!,
                    ShortDescription = productSeed.ShortDescription,
                    Description = productSeed.Description,
                    Specifications = productSeed.Specifications.GetRawText(),
                    CategoryId = category.Id,
                    Category = category,
                    BrandId = brand.Id,
                    Brand = brand,
                    Variants = variants
                };

                dbContext.Products.Add(product);
                result.ProductsAdded++;
                result.VariantsAdded += variants.Count;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static void ValidateSeedData(SeedDataDocument seedData)
    {
        if (seedData.Categories is null || seedData.Brands is null || seedData.Products is null)
        {
            throw new InvalidDataException("Seed JSON must contain categories, brands, and products arrays.");
        }

        var productSlugs = new HashSet<string>(StringComparer.Ordinal);
        var skus = new HashSet<string>(StringComparer.Ordinal);
        foreach (var product in seedData.Products)
        {
            if (string.IsNullOrWhiteSpace(product.Name) || string.IsNullOrWhiteSpace(product.Slug) ||
                string.IsNullOrWhiteSpace(product.CategorySlug) || string.IsNullOrWhiteSpace(product.BrandSlug))
            {
                throw new InvalidDataException("Each product must have name, slug, categorySlug, and brandSlug.");
            }

            if (!productSlugs.Add(product.Slug))
            {
                throw new InvalidDataException($"Duplicate product slug '{product.Slug}' in seed JSON.");
            }

            if (product.Specifications.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException($"Specifications for product '{product.Slug}' must be a JSON object.");
            }

            if (product.Images is { Count: > 0 })
            {
                throw new InvalidDataException(
                    $"Product '{product.Slug}' has images, but image seeding is not implemented.");
            }

            if (product.Variants is null || product.Variants.Count == 0)
            {
                throw new InvalidDataException($"Product '{product.Slug}' must contain at least one variant.");
            }

            foreach (var variant in product.Variants)
            {
                if (string.IsNullOrWhiteSpace(variant.Name) || string.IsNullOrWhiteSpace(variant.Sku))
                {
                    throw new InvalidDataException($"Every variant for product '{product.Slug}' must have name and sku.");
                }

                if (variant.Sku.Length > 64)
                {
                    throw new InvalidDataException($"SKU '{variant.Sku}' exceeds the 64-character database limit.");
                }

                if (!skus.Add(variant.Sku))
                {
                    throw new InvalidDataException($"Duplicate SKU '{variant.Sku}' in seed JSON.");
                }

                if (variant.Price <= 0 || variant.StockQuantity < 0 ||
                    (variant.OriginalPrice.HasValue && variant.OriginalPrice.Value < 0))
                {
                    throw new InvalidDataException(
                        $"Variant '{variant.Sku}' must have a positive price and non-negative original price and stock.");
                }
            }
        }
    }

    private sealed class SeedDataDocument
    {
        public List<SeedCategory>? Categories { get; set; }
        public List<SeedBrand>? Brands { get; set; }
        public List<ProductSeed>? Products { get; set; }
    }

    private sealed class SeedCategory
    {
        public string? Name { get; set; }
        public string? Slug { get; set; }
    }

    private sealed class SeedBrand
    {
        public string? Name { get; set; }
        public string? Slug { get; set; }
    }

    private sealed class ProductSeed
    {
        public string? Name { get; set; }
        public string? Slug { get; set; }
        public string? CategorySlug { get; set; }
        public string? BrandSlug { get; set; }
        public string? ShortDescription { get; set; }
        public string? Description { get; set; }
        public JsonElement Specifications { get; set; }
        public List<JsonElement>? Images { get; set; }
        public List<VariantSeed>? Variants { get; set; }
    }

    private sealed class VariantSeed
    {
        public string? Name { get; set; }
        public string? Sku { get; set; }
        public string? Color { get; set; }
        public string? Storage { get; set; }
        public long Price { get; set; }
        public long? OriginalPrice { get; set; }
        public int StockQuantity { get; set; }
        public string? ImageUrl { get; set; }
    }
}

public sealed class CatalogSeedResult
{
    public int ProductsAdded { get; internal set; }
    public int VariantsAdded { get; internal set; }
    public int ProductsSkipped { get; internal set; }
}
