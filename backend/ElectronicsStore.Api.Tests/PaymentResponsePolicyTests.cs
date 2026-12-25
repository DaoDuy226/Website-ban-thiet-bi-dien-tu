using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Payments;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class PaymentResponsePolicyTests
{
    [Fact]
    public void VnPayDeadlineRemainsAnchoredToFirstAttemptAfterRetries()
    {
        var firstAttempt = new Payment { Id = 4, CreatedAt = new DateTime(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc) };
        var retry = new Payment { Id = 9, CreatedAt = firstAttempt.CreatedAt.AddMinutes(14), ExpiresAt = firstAttempt.CreatedAt.AddMinutes(29) };
        var order = new Order { PaymentMethod = PaymentMethod.VnPay, Payments = [retry, firstAttempt] };

        Assert.Equal(firstAttempt.CreatedAt.AddMinutes(15), PaymentResponsePolicy.GetVnPayDeadline(order));
        Assert.False(PaymentResponsePolicy.IsExpiredVnPayReplay(order, firstAttempt.CreatedAt.AddMinutes(14).AddSeconds(59)));
        Assert.True(PaymentResponsePolicy.IsExpiredVnPayReplay(order, firstAttempt.CreatedAt.AddMinutes(15)));
    }

    [Fact]
    public void VnPayDeadlineIsAbsentWhenOrderHasNoPaymentAttempt()
    {
        var order = new Order { PaymentMethod = PaymentMethod.VnPay };

        Assert.Null(PaymentResponsePolicy.GetVnPayDeadline(order));
        Assert.False(PaymentResponsePolicy.IsExpiredVnPayReplay(order, DateTime.UtcNow));
    }
    [Fact]
    public void SuccessfulPaymentIsNeverReportedAsExpired()
    {
        var firstAttempt = new Payment
        {
            Id = 1,
            Status = PaymentAttemptStatus.Succeeded,
            CreatedAt = new DateTime(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc)
        };
        var order = new Order
        {
            PaymentMethod = PaymentMethod.VnPay,
            PaymentStatus = PaymentStatus.Paid,
            Payments = [firstAttempt]
        };

        Assert.False(PaymentResponsePolicy.IsExpiredVnPayReplay(order, firstAttempt.CreatedAt.AddMinutes(20)));
    }
}