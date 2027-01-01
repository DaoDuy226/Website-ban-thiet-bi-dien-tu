namespace ElectronicsStore.Api.Entities;

/// <summary>Đơn hàng. Giá, tên sản phẩm và địa chỉ được lưu lại tại thời điểm đặt.</summary>
public class Order
{
    public int Id { get; set; }
    /// <summary>Mã đơn hiển thị cho khách, ví dụ "DH000501".</summary>
    public string OrderNumber { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;

    // Thông tin giao hàng
    public string RecipientName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string AddressLine { get; set; } = string.Empty;
    public string? Note { get; set; }

    public PaymentMethod PaymentMethod { get; set; }
    public OrderStatus OrderStatus { get; set; }
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Unpaid;

    // Tiền (VND). TotalAmount = Subtotal - DiscountAmount + ShippingFee
    public long Subtotal { get; set; }
    public long DiscountAmount { get; set; }
    public long ShippingFee { get; set; }
    public long TotalAmount { get; set; }

    public int? CouponId { get; set; }
    public string? CouponCode { get; set; }
    public int? WalletClaimId { get; set; }
    public string? FreeShippingReason { get; set; }

    /// <summary>Giá trị header Idempotency-Key, chống tạo trùng đơn khi khách bấm gửi lại.</summary>
    public string? IdempotencyKey { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public DateTime? PaidAt { get; set; }

    public AppUser User { get; set; } = null!;
    public Coupon? Coupon { get; set; }
    public ICollection<OrderItem> Items { get; set; } = [];
    public ICollection<Payment> Payments { get; set; } = [];
}
