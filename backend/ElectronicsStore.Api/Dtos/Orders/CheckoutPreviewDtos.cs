using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Orders;

public sealed class CheckoutPreviewRequest
{
    public string CartVersion { get; set; } = string.Empty;
    public string? CouponCode { get; set; }

    [Range(1, int.MaxValue)]
    public int? WalletClaimId { get; set; }
}

public sealed record CheckoutPreviewResponse(
    string CartVersion,
    string Currency,
    string? CouponCode,
    long Subtotal,
    long DiscountAmount,
    long ShippingFee,
    long TotalAmount,
    int? WalletClaimId = null,
    string? FreeShippingReason = null);
