using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Services.Orders;

/// <summary>
/// Đổi enum trạng thái đơn sang chữ snake_case cho khớp front-end (pending_confirmation, vnpay...) và ngược lại.
/// Viết tay thay vì dùng JsonStringEnumConverter vì PaymentMethod.VnPay phải ra "vnpay" chứ không phải "vn_pay".
/// </summary>
public static class OrderEnumText
{
    private static readonly Dictionary<OrderStatus, string> OrderStatusNames = new()
    {
        [OrderStatus.PendingPayment] = "pending_payment",
        [OrderStatus.PendingConfirmation] = "pending_confirmation",
        [OrderStatus.Confirmed] = "confirmed",
        [OrderStatus.Shipping] = "shipping",
        [OrderStatus.Delivered] = "delivered",
        [OrderStatus.Cancelled] = "cancelled",
    };

    private static readonly Dictionary<PaymentStatus, string> PaymentStatusNames = new()
    {
        [PaymentStatus.Unpaid] = "unpaid",
        [PaymentStatus.Paid] = "paid",
    };

    private static readonly Dictionary<PaymentMethod, string> PaymentMethodNames = new()
    {
        [PaymentMethod.Cod] = "cod",
        [PaymentMethod.VnPay] = "vnpay",
    };

    public static string ToText(this OrderStatus value) => OrderStatusNames[value];
    public static string ToText(this PaymentStatus value) => PaymentStatusNames[value];
    public static string ToText(this PaymentMethod value) => PaymentMethodNames[value];

    public static bool TryParseOrderStatus(string? text, out OrderStatus value) => TryParse(OrderStatusNames, text, out value);
    public static bool TryParsePaymentStatus(string? text, out PaymentStatus value) => TryParse(PaymentStatusNames, text, out value);

    private static bool TryParse<T>(Dictionary<T, string> names, string? text, out T value) where T : struct, Enum
    {
        var key = text?.Trim().ToLowerInvariant();
        foreach (var (enumValue, name) in names)
        {
            if (name == key)
            {
                value = enumValue;
                return true;
            }
        }

        value = default;
        return false;
    }
}
