using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Services.Orders;

/// <summary>
/// Quy tắc admin chuyển trạng thái đơn (theo docs/api-mua-hang-admin.md mục 5):
///   pending_confirmation → confirmed, hoặc cancelled nếu chưa thanh toán
///   confirmed            → shipping,  hoặc cancelled nếu chưa thanh toán
///   shipping             → delivered (đơn COD: đồng thời ghi nhận đã thu tiền)
///   pending_payment      → chỉ back-end đổi khi VNPay xác nhận, admin không đổi tay
///   delivered, cancelled → kết thúc, không đổi nữa
/// </summary>
public static class OrderStatusRules
{
    /// <summary>Trả null nếu được phép chuyển, ngược lại trả câu báo lỗi tiếng Việt.</summary>
    public static string? CheckTransition(Order order, OrderStatus next)
    {
        var current = order.OrderStatus;

        switch (current)
        {
            case OrderStatus.Delivered:
            case OrderStatus.Cancelled:
                return "Đơn đã kết thúc, không thể đổi trạng thái.";
            case OrderStatus.PendingPayment:
                return "Đơn đang chờ VNPay xác nhận thanh toán, admin chưa thể đổi trạng thái.";
        }

        if (next == OrderStatus.Cancelled)
        {
            if (current == OrderStatus.Shipping)
            {
                return "Đơn đang giao, không thể hủy.";
            }
            return order.PaymentStatus == PaymentStatus.Paid
                ? "Đơn đã thanh toán, chưa hỗ trợ hủy và hoàn tiền."
                : null;
        }

        var allowedNext = current switch
        {
            OrderStatus.PendingConfirmation => OrderStatus.Confirmed,
            OrderStatus.Confirmed => OrderStatus.Shipping,
            OrderStatus.Shipping => OrderStatus.Delivered,
            _ => (OrderStatus?)null
        };

        return next == allowedNext
            ? null
            : "Không thể chuyển đơn sang trạng thái này từ trạng thái hiện tại.";
    }
}
