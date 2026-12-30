namespace ElectronicsStore.Api.Dtos.Coupons;

using ElectronicsStore.Api.Entities;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Fields used to create or update an administrative coupon. DiscountType, DiscountValue, MinOrderAmount, StartsAt, EndsAt and IsActive
/// are nullable only so a missing field is rejected instead of silently becoming 0 or false.
/// Description, MaxDiscountAmount and UsageLimit are optional: null means none or unlimited.
/// </summary>
public sealed record AdminCouponRequest(string? Code, string? Description, [property: JsonConverter(typeof(CouponDiscountTypeJsonConverter))] DiscountType? DiscountType, long? DiscountValue, long? MaxDiscountAmount, long? MinOrderAmount, DateTime? StartsAt, DateTime? EndsAt, int? UsageLimit, bool? IsActive);
/// <summary>Coupon active state.</summary>
public sealed record AdminCouponStatusRequest(bool? IsActive);
/// <summary>Coupon configuration and usage counters.</summary>
public sealed record AdminCouponDto(int Id, string Code, string? Description, [property: JsonConverter(typeof(CouponDiscountTypeJsonConverter))] DiscountType DiscountType, long DiscountValue, long? MaxDiscountAmount, long MinOrderAmount, DateTime StartsAt, DateTime EndsAt, int? UsageLimit, int UsedCount, bool IsActive);
/// <summary>One page of coupon results.</summary>
public sealed record AdminCouponPageDto(IReadOnlyList<AdminCouponDto> Items, int Page, int PageSize, int TotalCount);
/// <summary>Statistics are aggregated over orders created in the requested UTC range. OrderCount, TotalDiscountAmount, GrossSubtotal, and NetOrderAmountAfterDiscountAndShipping include cancelled orders. PaidOrderCount and PaidRevenue include only paid, non-cancelled orders. UnpaidOrderCount includes unpaid, non-cancelled orders. CancelledOrderCount is reported separately.</summary>
public sealed record AdminCouponStatisticsDto(int OrderCount, long TotalDiscountAmount, long GrossSubtotal, long NetOrderAmountAfterDiscountAndShipping, int PaidOrderCount, long PaidRevenue, int UnpaidOrderCount, int CancelledOrderCount);

/// <summary>Statistics use non-cancelled orders; Revenue sums TotalAmount only for orders with PaymentStatus Paid.</summary>
public sealed record AdminPromotionCouponStatsDto(string Code, int OrderCount, long TotalDiscount, long Revenue);

/// <summary>Historical Flash Sale order item aggregates; revenue is paid, non-cancelled line total.</summary>
public sealed record AdminPromotionFlashSaleStatsDto(int FlashSaleId, string Name, int QuantitySold, long Revenue);

/// <summary>Promotion statistics aggregated from non-cancelled orders within the selected creation date range.</summary>
public sealed record AdminPromotionStatsDto(
    IReadOnlyList<AdminPromotionCouponStatsDto> Coupons,
    IReadOnlyList<AdminPromotionFlashSaleStatsDto> FlashSales);

/// <summary>JSON contract for Coupon discount types, scoped to Coupon DTO fields.</summary>
public sealed class CouponDiscountTypeJsonConverter : JsonConverter<DiscountType>
{
    public override DiscountType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Coupon discountType must be a string.");
        }

        return reader.GetString() switch
        {
            "fixedAmount" => DiscountType.FixedAmount,
            "percent" => DiscountType.Percent,
            _ => throw new JsonException("Coupon discountType must be fixedAmount or percent.")
        };
    }

    public override void Write(Utf8JsonWriter writer, DiscountType value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value switch
        {
            DiscountType.FixedAmount => "fixedAmount",
            DiscountType.Percent => "percent",
            _ => throw new JsonException("Coupon discountType is invalid.")
        });
    }
}
