namespace ElectronicsStore.Api.Entities;

public enum OrderStatus
{
    PendingPayment,       // chờ thanh toán VNPay
    PendingConfirmation,  // chờ admin xác nhận
    Confirmed,
    Shipping,
    Delivered,
    Cancelled
}

public enum PaymentStatus
{
    Unpaid,
    Paid
}

public enum PaymentMethod
{
    Cod,
    VnPay
}

public enum PaymentAttemptStatus
{
    Pending,
    Succeeded,
    Failed,
    Cancelled,
    Expired
}
public enum PaymentReconciliationStatus
{
    PendingReview,
    Resolved
}

public enum DiscountType
{
    FixedAmount,
    Percent
}
