using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Admin;

/// <summary>
/// Tham số của GET /api/admin/orders. Ví dụ ?page=1&amp;pageSize=20&amp;orderStatus=pending_confirmation&amp;paymentStatus=unpaid&amp;q=DH0005
/// </summary>
public sealed class AdminOrderQuery
{
    [Range(1, int.MaxValue, ErrorMessage = "Trang phải từ 1 trở lên.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "Số dòng mỗi trang từ 1 đến 100.")]
    public int PageSize { get; set; } = 20;

    /// <summary>pending_payment, pending_confirmation, confirmed, shipping, delivered, cancelled</summary>
    public string? OrderStatus { get; set; }

    /// <summary>unpaid, paid</summary>
    public string? PaymentStatus { get; set; }

    /// <summary>Tìm theo mã đơn (một phần mã cũng được).</summary>
    public string? Q { get; set; }
}

/// <summary>Một dòng trong bảng đơn hàng admin.</summary>
public record AdminOrderListItemDto(
    int OrderId,
    string OrderNumber,
    DateTime CreatedAt,
    string OrderStatus,
    string PaymentMethod,
    string PaymentStatus,
    long TotalAmount,
    string Currency,
    string RecipientName);

public record AdminOrderListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<AdminOrderListItemDto> Items);

public record ShippingAddressDto(string RecipientName, string Phone, string AddressLine);

public record AdminOrderItemDto(
    int ProductId,
    int VariantId,
    string ProductName,
    string VariantName,
    string? ImageUrl,
    long UnitPrice,
    int Quantity,
    long LineTotal);

/// <summary>Chi tiết đơn cho admin, cùng cấu trúc với chi tiết đơn của khách, thêm thông tin người đặt.</summary>
public record AdminOrderDetailDto(
    int OrderId,
    string OrderNumber,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    string OrderStatus,
    string PaymentMethod,
    string PaymentStatus,
    DateTime? PaidAt,
    string Currency,
    string CustomerEmail,
    ShippingAddressDto ShippingAddress,
    string? Note,
    IReadOnlyList<AdminOrderItemDto> Items,
    long Subtotal,
    string? CouponCode,
    long DiscountAmount,
    long ShippingFee,
    long TotalAmount);

/// <summary>Body của PATCH /api/admin/orders/{orderId}/status</summary>
public sealed class UpdateOrderStatusRequest
{
    /// <summary>Trạng thái admin đang nhìn thấy trên màn hình (chống cập nhật dựa trên dữ liệu cũ).</summary>
    [Required(ErrorMessage = "Thiếu trạng thái hiện tại của đơn.")]
    public string ExpectedOrderStatus { get; set; } = string.Empty;

    /// <summary>Trạng thái muốn chuyển sang.</summary>
    [Required(ErrorMessage = "Vui lòng chọn trạng thái mới.")]
    public string OrderStatus { get; set; } = string.Empty;
}

/// <summary>Tham số của GET /api/admin/dashboard?from=2026-12-06&amp;to=2026-12-07&amp;top=5</summary>
public sealed class DashboardQuery
{
    /// <summary>Ngày bắt đầu, dạng YYYY-MM-DD (giờ Việt Nam).</summary>
    [Required(ErrorMessage = "Vui lòng chọn ngày bắt đầu.")]
    public DateOnly? From { get; set; }

    /// <summary>Ngày kết thúc, dạng YYYY-MM-DD (giờ Việt Nam), tính cả ngày này.</summary>
    [Required(ErrorMessage = "Vui lòng chọn ngày kết thúc.")]
    public DateOnly? To { get; set; }

    [Range(1, 20, ErrorMessage = "Số sản phẩm bán chạy từ 1 đến 20.")]
    public int Top { get; set; } = 5;
}

public record RevenueByDayDto(string Date, long Revenue);

public record TopProductDto(int ProductId, string ProductName, string? ImageUrl, int QuantitySold);

public record DashboardDto(
    string From,
    string To,
    string TimeZone,
    string Currency,
    int OrderCount,
    int PaidOrderCount,
    long Revenue,
    IReadOnlyList<RevenueByDayDto> RevenueByDay,
    IReadOnlyList<TopProductDto> TopProducts);
