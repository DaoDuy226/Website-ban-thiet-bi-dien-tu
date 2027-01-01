using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Dtos.Coupons;
using ElectronicsStore.Api.Dtos.Marketing;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Catalog;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace ElectronicsStore.Api.Tests;

/// <summary>Danh sách null ở flash sale, coupon thiếu trường, sản phẩm và danh mục đã ẩn.</summary>
public sealed class ValidationAndVisibilityTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private const string FullCoupon =
        """{"code":"TEST","discountType":"percent","discountValue":10,"minOrderAmount":0,"startsAt":"2026-12-24T00:00:00Z","endsAt":"2026-12-25T00:00:00Z","isActive":true}""";

    [Theory]
    [InlineData("""{"items":null}""", false)]
    [InlineData("""{"items":[null]}""", false)]
    [InlineData("""{"items":[]}""", false)]
    [InlineData("""{"items":[{"variantId":1,"salePrice":1000,"quantity":1}]}""", true)]
    public void FlashSaleItemsRejectNull(string json, bool expected) =>
        Assert.Equal(expected, IsValid(JsonSerializer.Deserialize<UpsertFlashSaleItemsRequest>(json, WebJson)!));

    [Theory]
    [InlineData("null", false)]
    [InlineData("[null]", false)]
    [InlineData("[]", true)]    // tạo đợt trước, thêm biến thể sau
    public void NewFlashSaleAllowsEmptyButNotNullItems(string items, bool expected)
    {
        var json = $$"""{"name":"Sale","startsAt":"2026-12-24T00:00:00Z","endsAt":"2026-12-25T00:00:00Z","items":{{items}}}""";

        Assert.Equal(expected, IsValid(JsonSerializer.Deserialize<CreateFlashSaleRequest>(json, WebJson)!));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("[]")]
    public void NewProductNeedsRealVariants(string variants)
    {
        var json = $$"""{"name":"Máy","categoryId":1,"brandId":1,"variants":{{variants}}}""";

        Assert.False(IsValid(JsonSerializer.Deserialize<AdminCreateProductRequest>(json, WebJson)!));
    }

    [Theory]
    [InlineData("discountType")]
    [InlineData("discountValue")]
    [InlineData("minOrderAmount")]
    [InlineData("startsAt")]
    [InlineData("endsAt")]
    [InlineData("isActive")]
    public void CouponReportsTheMissingField(string field)
    {
        var body = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(FullCoupon)!;
        body.Remove(field);

        var result = AdminCouponsController.Validate(ParseCoupon(JsonSerializer.Serialize(body)));

        Assert.NotNull(result);
        Assert.Equal(400, result.StatusCode);
        var problem = Assert.IsType<ValidationProblemDetails>(result.Value);
        Assert.Equal(field, Assert.Single(problem.Errors).Key);
    }

    [Fact]
    public void CouponWithoutOptionalFieldsIsValid() =>
        Assert.Null(AdminCouponsController.Validate(ParseCoupon(FullCoupon)));

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    public void HiddenProductCategoryOrVariantIsNotVisible(bool product, bool category, bool variant, bool expected)
    {
        var item = new Product
        {
            IsActive = product,
            Category = new Category { IsActive = category },
            Variants = [new ProductVariant { IsActive = variant }]
        };
        item.Variants.Single().Product = item;

        Assert.Equal(expected, new[] { item }.AsQueryable().VisibleToCustomers().Any());
        Assert.Equal(expected, AdminFlashSalesController.IsSellable(item.Variants.Single()));
    }

    private static AdminCouponRequest ParseCoupon(string json) =>
        JsonSerializer.Deserialize<AdminCouponRequest>(json, WebJson)!;

    private static bool IsValid(object request) =>
        Validator.TryValidateObject(request, new ValidationContext(request), null, validateAllProperties: true);
}
