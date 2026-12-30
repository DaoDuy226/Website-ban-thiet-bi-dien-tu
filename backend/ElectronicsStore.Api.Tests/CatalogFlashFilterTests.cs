using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Extensions;
using ElectronicsStore.Api.Services.Catalog;
using ElectronicsStore.Api.Services.Marketing;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElectronicsStore.Api.Tests;

/// <summary>Lọc, sắp xếp danh mục theo giá flash sale, lọc thông số theo từng từ, header Retry-After.</summary>
public sealed class CatalogFlashFilterTests
{
    private static ProductVariant Variant(
        int id, long price, int stock = 5, string name = "Mặc định", string? storage = null, long? originalPrice = null) => new()
        {
            Id = id,
            Name = name,
            Sku = $"SKU-{id}",
            Price = price,
            OriginalPrice = originalPrice,
            StockQuantity = stock,
            Storage = storage
        };

    private static CatalogProductRow Row(
        int id, string specsJson, ProductVariant[] variants, params (int VariantId, long SalePrice)[] flash) => new()
        {
            Product = new Product
            {
                Id = id,
                Name = "Samsung Galaxy S25",
                Slug = $"san-pham-{id}",
                Category = new Category { Name = "Điện thoại", Slug = "dien-thoai" },
                Brand = new Brand { Name = "Samsung", Slug = "samsung" },
                Variants = variants.ToList()
            },
            Specs = SpecCatalog.Normalize(SpecParser.Parse(specsJson)),
            FlashSales = flash.ToDictionary(
                f => f.VariantId,
                f => new ActiveFlashSalePrice(1, f.VariantId, f.SalePrice, 5, DateTime.UtcNow.AddHours(1)))
        };

    private static List<int> SortedIds(string sort, params CatalogProductRow[] rows) =>
        CatalogSorter.Sort(rows.Select(r => new CatalogMatch(r, r.Product.Variants.ToList())), sort)
            .Select(x => x.Row.Product.Id)
            .ToList();

    [Fact]
    public void PriceFilterUsesFlashSalePrice()
    {
        var row = Row(1, "{}", [Variant(10, 20_990_000)], (10, 18_990_000));

        Assert.True(new CatalogFilter(new ProductQuery { MaxPrice = 19_000_000 }).Matches(row));
        Assert.False(new CatalogFilter(new ProductQuery { MinPrice = 20_000_000 }).Matches(row));
    }

    [Fact]
    public void OutOfStockVariantKeepsBasePrice()
    {
        var row = Row(1, "{}", [Variant(10, 20_990_000, stock: 0)], (10, 18_990_000));

        Assert.False(new CatalogFilter(new ProductQuery { MaxPrice = 19_000_000 }).Matches(row));
    }

    [Fact]
    public void SortUsesFlashSalePrice()
    {
        var onSale = Row(1, "{}", [Variant(10, 20_000_000)], (10, 10_000_000));
        var cheap = Row(2, "{}", [Variant(20, 15_000_000, originalPrice: 16_000_000)]);

        Assert.Equal(new[] { 1, 2 }, SortedIds("price-asc", cheap, onSale));
        Assert.Equal(new[] { 2, 1 }, SortedIds("price-desc", onSale, cheap));
        Assert.Equal(new[] { 1, 2 }, SortedIds("discount-desc", cheap, onSale));
    }

    [Fact]
    public void DefaultVariantIsCheapestAfterFlashSale()
    {
        var row = Row(1, "{}", [Variant(10, 18_000_000), Variant(11, 20_000_000)], (11, 15_000_000));

        Assert.Equal(11, CatalogMapper.PickDefault(row, row.Product.Variants.ToList())!.Id);
    }

    [Theory]
    [InlineData("16 GB", "8 GB / 16 GB DDR4", true)]
    [InlineData("8 GB", "8 GB / 16 GB DDR4", true)]
    [InlineData("8GB", "8 GB", true)]
    [InlineData("8 GB", "8/12 GB tùy biến thể", true)]
    [InlineData("12 GB", "8/12 GB tùy biến thể", true)]
    [InlineData("6 GB", "8/16 GB tùy cấu hình", false)]
    [InlineData("512 GB", "512 GB/1 TB tùy cấu hình", true)]
    [InlineData("512 TB", "512 GB/1 TB tùy cấu hình", false)]
    [InlineData("6 GB", "16 GB", false)]
    [InlineData("8 GB", "18 GB", false)]
    [InlineData("120 Hz", "120Hz", true)]
    [InlineData("120 Hz", "1-120Hz LTPO", true)]
    [InlineData("20 Hz", "120Hz", false)]
    [InlineData("Wi-Fi 6", "5G, Wi-Fi 6E, USB-C", false)]
    [InlineData("Wi-Fi 6", "5G, Wi-Fi 6, USB-C", true)]
    [InlineData("5G", "Bluetooth 5.3, Wi-Fi, GPS", false)]
    [InlineData("4G,5G", "5G, USB-C", true)]
    [InlineData("---", "8 GB", false)]
    public void SpecOptionsMatchWholeTokens(string options, string value, bool expected) =>
        Assert.Equal(expected, new SpecMatcher(options).Matches(value));

    [Fact]
    public void RamFilterReturnsOnlyTheVariantWithThatRam()
    {
        var laptop = Row(1, """{"RAM":"8 GB / 16 GB DDR4"}""",
        [
            Variant(10, 12_000_000, name: "8 GB RAM / 512 GB SSD"),
            Variant(11, 15_000_000, name: "16 GB RAM / 512 GB SSD")
        ]);

        var matching = new CatalogFilter(new ProductQuery { Ram = "16 GB" }).MatchingVariants(laptop);

        Assert.Equal(11, Assert.Single(matching).Id);
    }

    [Fact]
    public void RamFilterDoesNotUseStorageInVariantName()
    {
        var phone = Row(1, """{"RAM":"8 GB"}""", [Variant(10, 12_000_000, name: "128 GB", storage: "128 GB")]);

        Assert.True(new CatalogFilter(new ProductQuery { Ram = "8 GB" }).Matches(phone));
        Assert.False(new CatalogFilter(new ProductQuery { Ram = "128 GB" }).Matches(phone));
    }

    [Fact]
    public void BlankVariantStorageFallsBackToSpec()
    {
        var row = Row(1, """{"Ổ cứng":"512 GB / 1 TB SSD"}""", [Variant(10, 12_000_000, storage: "")]);

        Assert.True(new CatalogFilter(new ProductQuery { Storage = "1 TB" }).Matches(row));
    }

    [Theory]
    [InlineData("samsung s25", true)]
    [InlineData("dien thoai galaxy", true)]
    [InlineData("samsung iphone", false)]
    public void SearchNeedsEveryKeywordButNotAdjacent(string q, bool expected) =>
        Assert.Equal(expected, new CatalogFilter(new ProductQuery { Q = q }).Matches(Row(1, "{}", [Variant(10, 1)])));

    [Fact]
    public void CorsExposesRetryAfterHeader()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddFrontendCors(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        var policy = provider.GetRequiredService<IOptions<CorsOptions>>().Value
            .GetPolicy(ElectronicsStore.Api.Extensions.ServiceCollectionExtensions.FrontendCorsPolicy);

        Assert.Contains("Retry-After", policy!.ExposedHeaders);
    }
}
