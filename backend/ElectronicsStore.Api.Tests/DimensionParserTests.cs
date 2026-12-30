using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Services.Catalog;
using Xunit;

namespace ElectronicsStore.Api.Tests;

/// <summary>Số đo sản phẩm (TrueScale / 3D), màu biến thể và dữ liệu seed.</summary>
public sealed class DimensionParserTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private const string Phone =
        """{"RAM":"8 GB","widthMm":71.6,"heightMm":147.6,"thicknessMm":7.8,"weightG":170,"screenInch":6.1,"formFactor":"phone"}""";

    [Fact]
    public void ReadsAllMeasurements() =>
        Assert.Equal(new ProductDimensionsDto(71.6, 147.6, 7.8, 170, 6.1, "phone"), DimensionParser.Parse(Phone));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("không phải JSON")]
    [InlineData("[1,2]")]
    [InlineData("""{"RAM":"8 GB"}""")]
    [InlineData("""{"widthMm":71.6,"heightMm":147.6}""")]
    [InlineData("""{"widthMm":0,"heightMm":147.6,"thicknessMm":7.8}""")]
    [InlineData("""{"widthMm":-1,"heightMm":147.6,"thicknessMm":7.8}""")]
    [InlineData("""{"widthMm":1000.1,"heightMm":147.6,"thicknessMm":7.8}""")]
    [InlineData("""{"widthMm":"abc","heightMm":147.6,"thicknessMm":7.8}""")]
    [InlineData("""{"widthMm":null,"heightMm":147.6,"thicknessMm":7.8}""")]
    [InlineData("""{"widthMm":[1],"heightMm":147.6,"thicknessMm":7.8}""")]
    public void MissingOrInvalidSizeReturnsNull(string? json) => Assert.Null(DimensionParser.Parse(json));

    [Fact]
    public void AcceptsNumericTextAndAnyKeyCase()
    {
        var result = DimensionParser.Parse("""{"WidthMM":"71,6","heightmm":"147.6","thicknessMm":7.8}""");

        Assert.Equal(new ProductDimensionsDto(71.6, 147.6, 7.8, null, null, null), result);
    }

    [Fact]
    public void BadOptionalValuesAreIgnoredAndFormFactorComesFromCategory()
    {
        var result = DimensionParser.Parse(
            """{"widthMm":1000,"heightMm":200,"thicknessMm":10,"weightG":-5,"screenInch":"to","formFactor":"xe"}""", "laptop");

        Assert.Equal(new ProductDimensionsDto(1000, 200, 10, null, null, "laptop"), result);
    }

    [Fact]
    public void WriteKeepsSpecsAndOnlyStoresCheckedMeasurements()
    {
        var specs = SpecParser.Parse("""{"RAM":"8 GB","widthMm":-5}""");

        var json = DimensionParser.Write(specs, new ProductDimensionsDto(71.6, 147.6, 7.8, 170, null, "phone"));

        Assert.Equal(71.6, DimensionParser.Parse(json)!.WidthMm);
        Assert.Equal("8 GB", SpecParser.Parse(json)["RAM"].GetString());
        Assert.Null(DimensionParser.Parse(DimensionParser.Write(specs, null)));
        Assert.Null(DimensionParser.Write(null, null));
    }

    [Fact]
    public void MeasurementsAreNotShownAsSpecs() =>
        Assert.Equal(new[] { "ram" }, SpecCatalog.Normalize(SpecParser.Parse(Phone)).Keys);

    [Fact]
    public void FormatsSizeAndWeight()
    {
        Assert.Equal("147,6 × 71,6 × 7,8 mm", DimensionParser.FormatSize(DimensionParser.Parse(Phone)));
        Assert.Equal("170 g", DimensionParser.FormatWeight(DimensionParser.Parse(Phone)));
        Assert.Equal("1,7 kg", DimensionParser.FormatWeight(new ProductDimensionsDto(1, 1, 1, 1700, null, null)));
        Assert.Null(DimensionParser.FormatSize(null));
        Assert.Null(DimensionParser.FormatWeight(null));
    }

    [Theory]
    [InlineData("""{"widthMm":71.6,"heightMm":147.6,"thicknessMm":0.5}""", true)]
    [InlineData("""{"widthMm":1000,"heightMm":1000,"thicknessMm":1000,"formFactor":"laptop"}""", true)]
    [InlineData("""{"widthMm":0,"heightMm":147.6,"thicknessMm":7.8}""", false)]
    [InlineData("""{"widthMm":-1,"heightMm":147.6,"thicknessMm":7.8}""", false)]
    [InlineData("""{"widthMm":1000.5,"heightMm":147.6,"thicknessMm":7.8}""", false)]
    [InlineData("""{"heightMm":147.6,"thicknessMm":7.8}""", false)]
    [InlineData("""{"widthMm":71.6,"heightMm":147.6,"thicknessMm":7.8,"weightG":0}""", false)]
    [InlineData("""{"widthMm":71.6,"heightMm":147.6,"thicknessMm":7.8,"formFactor":"xe"}""", false)]
    public void AdminRequestIsValidated(string json, bool expected)
    {
        var request = JsonSerializer.Deserialize<ProductDimensionsRequest>(json, WebJson)!;

        Assert.Equal(expected,
            Validator.TryValidateObject(request, new ValidationContext(request), null, validateAllProperties: true));
    }

    [Theory]
    [InlineData("""{"name":"Máy"}""", false)]
    [InlineData("""{"name":"Máy","dimensions":null}""", true)]
    public void UpdateCanTellMissingFromNull(string json, bool sent) =>
        Assert.Equal(sent, JsonSerializer.Deserialize<AdminProductRequest>(json, WebJson)!.DimensionsSent);

    [Theory]
    [InlineData("Đen", "#1F2020")]
    [InlineData("  titan TỰ nhiên ", "#C2BCB2")]
    [InlineData("Titan bạc xanh", "#A9B4BD")]
    [InlineData("Đen nhám", "#1F2020")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("Chuẩn", null)]
    public void ColorNamesMapToHex(string? name, string? expected) => Assert.Equal(expected, VariantColors.HexFor(name));

    [Fact]
    public void SeedFileHasMeasurementsInEveryCategoryAndKnownColors()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "SeedData", "seed-data.json");
        var json = File.ReadAllText(path);
        CatalogSeeder.ValidateSeedJson(json);

        using var document = JsonDocument.Parse(json);
        var products = document.RootElement.GetProperty("products").EnumerateArray().ToList();
        var measured = products
            .Where(p => DimensionParser.Parse(p.GetProperty("specifications").GetRawText()) is not null)
            .Select(p => p.GetProperty("categorySlug").GetString())
            .ToList();
        var unknownColors = products
            .SelectMany(p => p.GetProperty("variants").EnumerateArray())
            .Select(v => v.GetProperty("color").GetString())
            .Where(c => !string.IsNullOrWhiteSpace(c) && VariantColors.HexFor(c) is null)
            .ToList();

        Assert.Equal(28, measured.Count);
        Assert.Equal(5, measured.Distinct().Count());
        Assert.Empty(unknownColors);
    }

    [Fact]
    public void SeederAddsMeasurementsOnlyWhenProductHasNone()
    {
        var merged = CatalogSeeder.AddDimensions("""{"RAM":"8 GB (demo)"}""", Phone);

        Assert.Equal("8 GB (demo)", SpecParser.Parse(merged)["RAM"].GetString());
        Assert.Equal(147.6, DimensionParser.Parse(merged)!.HeightMm);
        Assert.Null(CatalogSeeder.AddDimensions("""{"widthMm":70,"heightMm":140,"thicknessMm":9}""", Phone));
        Assert.Null(CatalogSeeder.AddDimensions("JSON hỏng", Phone));
        Assert.Null(CatalogSeeder.AddDimensions("""{"RAM":"8 GB"}""", """{"RAM":"8 GB"}"""));
    }

    [Fact]
    public void SeedWithPartialMeasurementsIsRejected()
    {
        const string json = """{"categories":[],"brands":[],"products":[{"name":"A","slug":"a","categorySlug":"laptop","brandSlug":"asus","specifications":{"widthMm":10},"variants":[{"name":"A","sku":"A","price":1,"stockQuantity":1}]}]}""";

        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(json));
    }
}
