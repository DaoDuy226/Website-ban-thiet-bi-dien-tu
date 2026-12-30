using System.Text.Json;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Catalog;
using Xunit;

namespace ElectronicsStore.Api.Tests;

/// <summary>Regression test cho audit P0-1: thông số tiếng Việt/Anh phải về cùng một key chuẩn.</summary>
public sealed class SpecCatalogTests
{
    private static IReadOnlyDictionary<string, JsonElement> Specs(string json) =>
        SpecCatalog.Normalize(SpecParser.Parse(json));

    [Fact]
    public void VietnameseSeedKeysAreMappedToFrontendKeys()
    {
        var specs = Specs("""
            {"Màn hình":"6.7 inch OLED","Bộ xử lý":"A18 Pro","RAM":"8 GB","Bộ nhớ trong":"256 GB",
             "Pin":"4685 mAh","Tần số quét":"120 Hz","Kết nối":["5G","Wi-Fi 7"],"Hệ điều hành":"iOS 18"}
            """);

        Assert.Equal("6.7 inch OLED", specs["screen"].GetString());
        Assert.Equal("A18 Pro", specs["chip"].GetString());
        Assert.Equal("8 GB", specs["ram"].GetString());
        Assert.Equal("256 GB", specs["storage"].GetString());
        Assert.Equal("4685 mAh", specs["battery"].GetString());
        Assert.Equal("120 Hz", specs["refreshRate"].GetString());
        Assert.Equal(JsonValueKind.Array, specs["connectivity"].ValueKind);
        Assert.Equal("iOS 18", specs["os"].GetString());
        Assert.DoesNotContain("Màn hình", specs.Keys);
    }

    [Theory]
    [InlineData("CPU", "chip")]
    [InlineData("Ổ cứng", "storage")]
    [InlineData("Thời lượng pin", "battery")]
    [InlineData("Pin & Sạc", "battery")]
    [InlineData("Chống nước", "waterResistance")]
    [InlineData("Kháng nước", "waterResistance")]
    [InlineData("Kích thước", "Kích thước")]
    [InlineData("dimensions", "Kích thước")]
    [InlineData("tan so quet", "refreshRate")]
    [InlineData("refresh_rate", "refreshRate")]
    [InlineData("RefreshRate", "refreshRate")]
    public void AliasesAreCaseAndAccentInsensitive(string alias, string expected)
    {
        Assert.Equal(expected, SpecCatalog.CanonicalKey(alias));
    }

    [Fact]
    public void EnglishKeysAndUnknownKeysAreKept()
    {
        var specs = Specs("""{"screen":"6.1 inch","Cảm biến":"Gia tốc"}""");

        Assert.Equal("6.1 inch", specs["screen"].GetString());
        Assert.Equal("Gia tốc", specs["Cảm biến"].GetString());
        Assert.Equal("Cảm biến", SpecCatalog.LabelFor("Cảm biến"));
        Assert.Equal("Màn hình", SpecCatalog.LabelFor("screen"));
    }

    [Fact]
    public void DuplicateAliasesKeepFirstNonEmptyValue()
    {
        var specs = Specs("""{"Pin":"","Thời lượng pin":"20 giờ","battery":"khác"}""");

        Assert.Single(specs);
        Assert.Equal("20 giờ", specs["battery"].GetString());
    }

    [Fact]
    public void InvalidJsonGivesEmptySpecs()
    {
        Assert.Empty(Specs("{ not json"));
        Assert.Empty(Specs(null!));
    }

    private static CatalogProductRow Row(int id, string specsJson, string? storage = "256 GB")
    {
        var product = new Product
        {
            Id = id,
            Name = $"Sản phẩm {id}",
            Slug = $"san-pham-{id}",
            Specifications = specsJson,
            Category = new Category { Id = 1, Name = "Điện thoại", Slug = "dien-thoai" },
            CategoryId = 1,
            Brand = new Brand { Id = 1, Name = "Hãng", Slug = "hang" },
            Variants = [new ProductVariant { Id = id * 10, Name = "Mặc định", Sku = $"SKU-{id}", Price = 10_000_000, StockQuantity = 5, Storage = storage }]
        };
        return new CatalogProductRow { Product = product, Specs = SpecCatalog.Normalize(SpecParser.Parse(specsJson)) };
    }

    [Fact]
    public void FilterMatchesVietnameseAndEnglishKeysTheSameWay()
    {
        var vietnamese = Row(1, """{"RAM":"8 GB","Tần số quét":"120 Hz","Kết nối":["5G"]}""");
        var english = Row(2, """{"ram":"8 GB","refreshRate":"120 Hz","connectivity":"5G, USB-C"}""");
        var other = Row(3, """{"RAM":"12 GB","Tần số quét":"60 Hz","Kết nối":["4G"]}""");
        var filter = new CatalogFilter(new ProductQuery { Ram = "8 GB", RefreshRate = "120 Hz", Connectivity = "5G" });

        Assert.True(filter.Matches(vietnamese));
        Assert.True(filter.Matches(english));
        Assert.False(filter.Matches(other));
    }

    [Fact]
    public void StorageFilterFallsBackToNormalizedSpecWhenVariantHasNoStorage()
    {
        var laptop = Row(4, """{"Ổ cứng":"512 GB SSD"}""", storage: null);
        var filter = new CatalogFilter(new ProductQuery { Storage = "512 GB" });

        Assert.True(filter.Matches(laptop));
    }

    [Fact]
    public void CompareRowsPutVietnameseAndEnglishSpecsOnTheSameRow()
    {
        var a = Row(1, """{"Màn hình":"6.7 inch","Cảm biến":"Vân tay"}""");
        var b = Row(2, """{"screen":"6.1 inch","RAM":"8 GB"}""");

        var keys = ProductCompareController.OrderedSpecKeys([a, b]);

        Assert.Equal(new[] { "screen", "ram", "Cảm biến" }, keys);
    }
}
