using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Services.Payments;

public static class PaymentResponsePolicy
{
    public static readonly TimeSpan VnPayOrderWindow = TimeSpan.FromMinutes(15);

    public static DateTime? GetVnPayDeadline(Order order)
    {
        var firstAttempt = order.Payments.OrderBy(payment => payment.CreatedAt)
            .ThenBy(payment => payment.Id).FirstOrDefault();
        if (firstAttempt is null) return null;
        try
        {
            return NormalizeUtc(firstAttempt.CreatedAt).Add(VnPayOrderWindow);
        }
        catch (ArgumentOutOfRangeException)
        {
            return DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);
        }
    }
    public static Payment? LatestAttempt(Order order) => order.Payments
        .OrderByDescending(payment => payment.CreatedAt)
        .ThenByDescending(payment => payment.Id)
        .FirstOrDefault();

    public static bool IsExpiredVnPayReplay(Order order, DateTime nowUtc) =>
        order.PaymentMethod == PaymentMethod.VnPay
        && order.PaymentStatus == PaymentStatus.Unpaid
        && !order.Payments.Any(payment => payment.Status == PaymentAttemptStatus.Succeeded)
        && GetVnPayDeadline(order) is DateTime deadline
        && NormalizeUtc(nowUtc) >= deadline;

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
