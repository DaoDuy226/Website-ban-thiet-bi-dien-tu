namespace ElectronicsStore.Api.Entities;

public class CancelledOrderPaymentReconciliation
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int PaymentId { get; set; }
    public PaymentReconciliationStatus Status { get; set; } = PaymentReconciliationStatus.PendingReview;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
    public string? ResolutionNote { get; set; }
    public string? ResolvedByUserId { get; set; }

    public Order Order { get; set; } = null!;
    public Payment Payment { get; set; } = null!;
}
