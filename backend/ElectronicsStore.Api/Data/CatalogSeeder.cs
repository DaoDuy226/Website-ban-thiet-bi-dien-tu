using System.Data;
using System.Data.Common;
using System.Text.Json;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ElectronicsStore.Api.Data;

/// <summary>
/// Loads the demo catalog JSON. Existing products are not modified, except that seed products without any
/// measurement (widthMm, heightMm, ...) get the seed measurements added to Specifications.
/// </summary>
public sealed class CatalogSeeder(AppDbContext dbContext, ILogger<CatalogSeeder>? logger = null)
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
        return await SeedJsonAsync(json, cancellationToken);
    }

    internal async Task<CatalogSeedResult> SeedJsonAsync(string json, CancellationToken cancellationToken = default)
    {
        var seedData = DeserializeAndValidate(json);
        var products = seedData.Products!;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        return await RunWithRollbackAsync(async () =>
        {
            var categorySlugs = products
                .Select(product => product.CategorySlug!)
                .Distinct(StringComparer.Ordinal)
                .ToHashSet(StringComparer.Ordinal);
            var brandSlugs = products
                .Select(product => product.BrandSlug!)
                .Distinct(StringComparer.Ordinal)
                .ToHashSet(StringComparer.Ordinal);

            var categoriesBySlug = new Dictionary<string, Category>(StringComparer.Ordinal);
            foreach (var categorySlug in categorySlugs)
            {
                var category = await dbContext.Categories
                    .SingleOrDefaultAsync(item => item.Slug == categorySlug, cancellationToken);
                if (category is not null)
                    categoriesBySlug.Add(categorySlug, category);
            }

            var brandsBySlug = new Dictionary<string, Brand>(StringComparer.Ordinal);
            foreach (var brandSlug in brandSlugs)
            {
                var brand = await dbContext.Brands
                    .SingleOrDefaultAsync(item => item.Slug == brandSlug, cancellationToken);
                if (brand is not null)
                    brandsBySlug.Add(brandSlug, brand);
            }
            var seedProductSlugs = products.Select(product => product.Slug!).ToArray();
            var existingProductSlugs = await FindExistingProductSeedSlugsAsync(seedProductSlugs, cancellationToken);
            var seedVariants = products
                .SelectMany(product => product.Variants!.Select(variant => (Sku: variant.Sku!, ProductSlug: product.Slug!)))
                .ToArray();
            var conflictingSkuOwners = await FindConflictingSeedSkuOwnersAsync(seedVariants, cancellationToken);

            var result = new CatalogSeedResult();
            foreach (var productSeed in products)
            {
                foreach (var variantSeed in productSeed.Variants!)
                {
                    if (conflictingSkuOwners.TryGetValue(variantSeed.Sku!, out var existingProductSlug))
                    {
                        throw new InvalidDataException(
                            $"SKU '{variantSeed.Sku}' for product '{productSeed.Slug}' is already used by product '{existingProductSlug}'.");
                    }
                }

                if (!existingProductSlugs.Add(productSeed.Slug!))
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
                    variants.Add(new ProductVariant
                    {
                        Name = variantSeed.Name!,
                        Sku = variantSeed.Sku!,
                        Color = variantSeed.Color,
                        Storage = variantSeed.Storage,
                        Price = variantSeed.Price,
                        OriginalPrice = variantSeed.OriginalPrice,
                        StockQuantity = variantSeed.StockQuantity,
                        ImageUrl = NormalizeOptionalUrl(variantSeed.ImageUrl)
                    });
                }

                var images = (productSeed.Images ?? [])
                    .Select((url, index) => new ProductImage
                    {
                        Url = url.Trim(),
                        SortOrder = index
                    })
                    .ToList();
                var thumbnailUrl = NormalizeOptionalUrl(productSeed.ThumbnailUrl) ?? images.FirstOrDefault()?.Url;

                var product = new Product
                {
                    Name = productSeed.Name!,
                    Slug = productSeed.Slug!,
                    ShortDescription = productSeed.ShortDescription,
                    Description = productSeed.Description,
                    Specifications = productSeed.Specifications.GetRawText(),
                    ThumbnailUrl = thumbnailUrl,
                    CategoryId = category.Id,
                    Category = category,
                    BrandId = brand.Id,
                    Brand = brand,
                    Variants = variants,
                    Images = images
                };

                dbContext.Products.Add(product);
                result.ProductsAdded++;
                result.VariantsAdded += variants.Count;
            }

            result.DimensionsAdded = await AddMissingDimensionsAsync(products, cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }, () => transaction.RollbackAsync(CancellationToken.None), logger);
    }

    /// <summary>
    /// Runs the action and rolls back when it fails. A rollback failure (for example a broken connection)
    /// is only logged, so callers always see the error that caused the seed to fail.
    /// </summary>
    internal static async Task<T> RunWithRollbackAsync<T>(
        Func<Task<T>> action, Func<Task> rollback, ILogger? logger = null)
    {
        try
        {
            return await action();
        }
        catch
        {
            try
            {
                await rollback();
            }
            catch (Exception rollbackException)
            {
                logger?.LogWarning(rollbackException, "Catalog seed rollback failed. The original error is rethrown.");
            }
            throw;
        }
    }

    /// <summary>Databases seeded before measurements existed keep all their data and only gain the missing measurements.</summary>
    private async Task<int> AddMissingDimensionsAsync(List<ProductSeed> products, CancellationToken cancellationToken)
    {
        var seedsBySlug = products
            .Where(product => DimensionParser.Parse(product.Specifications.GetRawText()) is not null)
            .ToDictionary(product => product.Slug!, StringComparer.OrdinalIgnoreCase);
        if (seedsBySlug.Count == 0)
            return 0;

        var slugs = seedsBySlug.Keys.ToList();
        var existing = await dbContext.Products
            .Where(product => slugs.Contains(product.Slug))
            .ToListAsync(cancellationToken);
        var updated = 0;
        foreach (var product in existing)
        {
            if (!seedsBySlug.TryGetValue(product.Slug, out var seed))
                continue;
            var merged = AddDimensions(product.Specifications, seed.Specifications.GetRawText());
            if (merged is null)
                continue;
            product.Specifications = merged;
            updated++;
        }
        return updated;
    }

    /// <summary>Returns the merged JSON, or null when nothing should change (already measured, or unreadable JSON).</summary>
    internal static string? AddDimensions(string? currentJson, string seedJson)
    {
        var current = SpecParser.Parse(currentJson);
        var unreadable = current.Count == 0 && !string.IsNullOrWhiteSpace(currentJson) && currentJson.Trim() != "{}";
        if (unreadable || current.Keys.Any(DimensionParser.IsDimensionKey))
            return null;

        var dimensions = DimensionParser.Parse(seedJson);
        return dimensions is null ? null : DimensionParser.Write(current, dimensions);
    }

    private async Task<HashSet<string>> FindExistingProductSeedSlugsAsync(
        IReadOnlyList<string> seedSlugs, CancellationToken cancellationToken)
    {
        // Keep the SQL comparison on the indexed column so SQL Server applies that column's configured collation.
        var found = new HashSet<string>(StringComparer.Ordinal);
        if (seedSlugs.Count == 0)
            return found;

        var values = seedSlugs.Select((_, index) => $"(@slug{index})").ToArray();
        await using var command = CreateSeedValuesCommand(
            "SELECT seed.[Slug] FROM (VALUES {0}) AS seed([Slug]) " +
            "WHERE EXISTS (SELECT 1 FROM [Products] AS product WHERE product.[Slug] = seed.[Slug]);",
            values);
        for (var index = 0; index < seedSlugs.Count; index++)
            AddStringParameter(command, $"@slug{index}", seedSlugs[index], 220);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            found.Add(reader.GetString(0));
        return found;
    }

    private async Task<Dictionary<string, string>> FindConflictingSeedSkuOwnersAsync(
        IReadOnlyList<(string Sku, string ProductSlug)> seedVariants, CancellationToken cancellationToken)
    {
        // SQL Server compares both the SKU and owner slug using their actual column collations.
        var conflicts = new Dictionary<string, string>(StringComparer.Ordinal);
        if (seedVariants.Count == 0)
            return conflicts;

        var values = seedVariants.Select((_, index) => $"(@sku{index}, @productSlug{index})").ToArray();
        await using var command = CreateSeedValuesCommand(
            "SELECT seed.[Sku], owner.[Slug] FROM (VALUES {0}) AS seed([Sku], [ProductSlug]) " +
            "INNER JOIN [ProductVariants] AS variant ON variant.[Sku] = seed.[Sku] " +
            "INNER JOIN [Products] AS owner ON owner.[Id] = variant.[ProductId] " +
            "WHERE owner.[Slug] <> seed.[ProductSlug];",
            values);
        for (var index = 0; index < seedVariants.Count; index++)
        {
            AddStringParameter(command, $"@sku{index}", seedVariants[index].Sku, 64);
            AddStringParameter(command, $"@productSlug{index}", seedVariants[index].ProductSlug, 220);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            conflicts[reader.GetString(0)] = reader.GetString(1);
        return conflicts;
    }

    private DbCommand CreateSeedValuesCommand(string commandText, IReadOnlyList<string> values)
    {
        var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = string.Format(commandText, string.Join(", ", values));
        return command;
    }

    private static void AddStringParameter(DbCommand command, string name, string value, int size)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.DbType = DbType.String;
        parameter.Size = size;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    internal static bool IsEnabled(bool isDevelopment, IConfiguration configuration) =>
        isDevelopment && bool.TryParse(configuration["SeedCatalog:Enabled"], out var enabled) && enabled;

    internal static void ValidateSeedJson(string json) => _ = DeserializeAndValidate(json);

    private static SeedDataDocument DeserializeAndValidate(string json)
    {
        var seedData = JsonSerializer.Deserialize<SeedDataDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("Catalog seed file contains an empty JSON document.");
        ValidateSeedData(seedData);
        return seedData;
    }

    private static void ValidateSeedData(SeedDataDocument seedData)
    {
        if (seedData.Categories is null || seedData.Brands is null || seedData.Products is null)
        {
            throw new InvalidDataException("Seed JSON must contain categories, brands, and products arrays.");
        }

        var productSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var skus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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

            var specifications = SpecParser.Parse(product.Specifications.GetRawText());
            if (specifications.Keys.Any(DimensionParser.IsDimensionKey) && DimensionParser.Parse(specifications) is null)
            {
                throw new InvalidDataException(
                    $"Product '{product.Slug}' must have valid widthMm, heightMm, and thicknessMm (0 to 1000 mm), or none of them.");
            }

            ValidateImageUrl(product.ThumbnailUrl, $"product '{product.Slug}' thumbnailUrl");
            if (product.Images is not null)
            {
                foreach (var imageUrl in product.Images)
                {
                    if (string.IsNullOrWhiteSpace(imageUrl))
                    {
                        throw new InvalidDataException($"Product '{product.Slug}' contains an empty image URL.");
                    }

                    ValidateImageUrl(imageUrl, $"product '{product.Slug}' image");
                }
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

                ValidateImageUrl(variant.ImageUrl, $"variant '{variant.Sku}' imageUrl");
            }
        }
    }

    private static string? NormalizeOptionalUrl(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void ValidateImageUrl(string? url, string fieldDescription)
    {
        if (string.IsNullOrWhiteSpace(url))
            return;

        var trimmed = url.Trim();
        if (trimmed.Length > 500)
            throw new InvalidDataException($"Image URL for {fieldDescription} exceeds the 500-character database limit.");

        // "//host/a.png" and "/\\host/a.png" look root-relative but browsers load them from another host.
        var hasBackslash = trimmed.Contains('\\');
        var isRelative = trimmed.StartsWith('/') && !trimmed.StartsWith("//", StringComparison.Ordinal);
        var isHttp = Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        if (hasBackslash || (!isRelative && !isHttp))
            throw new InvalidDataException($"Image URL '{trimmed}' for {fieldDescription} must be a root-relative path or an http/https URL.");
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
        public string? ThumbnailUrl { get; set; }
        public List<string>? Images { get; set; }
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
    public int DimensionsAdded { get; internal set; }
}
