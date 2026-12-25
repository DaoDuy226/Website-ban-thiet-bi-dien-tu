using ElectronicsStore.Api.Dtos.Coupons;
using ElectronicsStore.Api.Entities;
using System.Text.Json;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class AdminCouponDiscountTypeJsonTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData("fixedAmount", DiscountType.FixedAmount)]
    [InlineData("percent", DiscountType.Percent)]
    public void RequestDeserializesCouponDiscountTypeStrings(string value, DiscountType expected)
    {
        var json = $$"""{"code":"TEST","description":null,"discountType":"{{value}}","discountValue":100,"maxDiscountAmount":null,"minOrderAmount":0,"startsAt":"2026-12-24T00:00:00Z","endsAt":"2026-12-25T00:00:00Z","usageLimit":null,"isActive":true}""";

        var request = JsonSerializer.Deserialize<AdminCouponRequest>(json, WebJson);

        Assert.NotNull(request);
        Assert.Equal(expected, request.DiscountType);
    }

    [Theory]
    [InlineData(DiscountType.FixedAmount, "fixedAmount")]
    [InlineData(DiscountType.Percent, "percent")]
    public void ResponseSerializesCouponDiscountTypeStrings(DiscountType value, string expected)
    {
        var dto = new AdminCouponDto(
            1, "TEST", null, value, 100, null, 0,
            DateTime.SpecifyKind(new DateTime(2026, 12, 24), DateTimeKind.Utc),
            DateTime.SpecifyKind(new DateTime(2026, 12, 25), DateTimeKind.Utc),
            null, 0, true);

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(dto, WebJson));

        Assert.Equal(expected, document.RootElement.GetProperty("discountType").GetString());
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("0")]
    public void RequestRejectsInvalidCouponDiscountType(string value)
    {
        var json = $$"""{"code":"TEST","description":null,"discountType":"{{value}}","discountValue":100,"maxDiscountAmount":null,"minOrderAmount":0,"startsAt":"2026-12-24T00:00:00Z","endsAt":"2026-12-25T00:00:00Z","usageLimit":null,"isActive":true}""";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<AdminCouponRequest>(json, WebJson));
    }

    [Fact]
    public void NonCouponEnumsKeepDefaultJsonNumberRepresentation()
    {
        Assert.Equal("0", JsonSerializer.Serialize(OrderStatus.PendingPayment, WebJson));
    }
}