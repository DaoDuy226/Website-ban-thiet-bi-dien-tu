using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Orders;

public sealed class CreateOrderRequest
{
    public string? CartVersion { get; set; }

    /// <summary>Payment method: cod or vnpay. Omitted values retain the COD behavior.</summary>
    public string? PaymentMethod { get; set; } = "cod";

    public bool TryGetPaymentMethod(out ElectronicsStore.Api.Entities.PaymentMethod method)
    {
        switch (PaymentMethod?.Trim().ToLowerInvariant())
        {
            case null:
            case "":
            case "cod":
                method = ElectronicsStore.Api.Entities.PaymentMethod.Cod;
                return true;
            case "vnpay":
                method = ElectronicsStore.Api.Entities.PaymentMethod.VnPay;
                return true;
            default:
                method = default;
                return false;
        }
    }

    [Required]
    public ShippingAddressRequest ShippingAddress { get; set; } = new();

    [StringLength(500)]
    public string? Note { get; set; }

    /// <summary>
    /// Expected cart contents. The API compares this list to the authenticated user's database cart;
    /// these values are never used as a source of price or inventory data.
    /// </summary>
    [Required]
    [MinLength(1, ErrorMessage = "Giỏ hàng không được để trống.")]
    public List<CheckoutItemRequest> Items { get; set; } = [];

    public long? ExpectedTotalAmount { get; set; }
    public string? CouponCode { get; set; }

    [Range(1, int.MaxValue)]
    public int? WalletClaimId { get; set; }
}

public sealed class ShippingAddressRequest
{
    [Required]
    [StringLength(100)]
    public string RecipientName { get; set; } = string.Empty;

    [Required]
    [Phone]
    [StringLength(20)]
    public string Phone { get; set; } = string.Empty;

    [Required]
    [StringLength(300)]
    public string AddressLine { get; set; } = string.Empty;
}

public sealed class CheckoutItemRequest
{
    [Range(1, int.MaxValue)]
    public int VariantId { get; set; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}

public record OrderItemResponse(
    int ProductId,
    int VariantId,
    string ProductName,
    string VariantName,
    string? ImageUrl,
    long UnitPrice,
    int Quantity,
    long LineTotal);

public record OrderResponse(
    int OrderId,
    string OrderNumber,
    DateTime CreatedAt,
    string OrderStatus,
    string PaymentMethod,
    string PaymentStatus,
    string? CouponCode,
    ShippingAddressRequest ShippingAddress,
    string? Note,
    IReadOnlyList<OrderItemResponse> Items,
    long Subtotal,
    long DiscountAmount,
    long ShippingFee,
    long TotalAmount,
    string Currency,
    string? PaymentUrl = null,
    string? TxnRef = null,
    DateTime? PaymentExpiresAt = null,
    int? WalletClaimId = null,
    string? FreeShippingReason = null);

public record OrderSummaryResponse(
    int OrderId,
    string OrderNumber,
    DateTime CreatedAt,
    string OrderStatus,
    string PaymentMethod,
    string PaymentStatus,
    long TotalAmount,
    string Currency,
    int ItemCount);

public record OrderHistoryResponse(
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    IReadOnlyList<OrderSummaryResponse> Items);
