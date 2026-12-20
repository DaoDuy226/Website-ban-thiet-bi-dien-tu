using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Services.Payments;

public static class PaymentResponsePolicy
{
    public static Payment? LatestAttempt(Order order) => order.Payments
        .OrderByDescending(payment => payment.CreatedAt)
        .ThenByDescending(payment => payment.Id)
        .FirstOrDefault();

    public static bool IsExpiredVnPayReplay(Order order, DateTime nowUtc) =>
        order.PaymentMethod == PaymentMethod.VnPay
        && IsExpiredPendingAttempt(LatestAttempt(order), nowUtc);

    public static bool IsExpiredPendingAttempt(Payment? payment, DateTime nowUtc) =>
        payment?.Status == PaymentAttemptStatus.Pending
        && payment.ExpiresAt is DateTime expiresAt
        && NormalizeUtc(expiresAt) <= NormalizeUtc(nowUtc);

    public static bool HasUsableUrl(Payment? payment, DateTime nowUtc) =>
        payment?.Status == PaymentAttemptStatus.Pending
        && !string.IsNullOrWhiteSpace(payment.PaymentUrl)
        && payment.ExpiresAt is DateTime expiresAt
        && NormalizeUtc(expiresAt) > NormalizeUtc(nowUtc);

    public static DateTime NormalizeUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        // SQL Server datetime2 does not retain DateTime.Kind; persisted values are UTC by convention.
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };
}
