namespace ElectronicsStore.Api.Entities;

public class PaymentReconciliationCase
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int DuplicatePaymentId { get; set; }
    public int PrimaryPaymentId { get; set; }
    public PaymentReconciliationStatus Status { get; set; } = PaymentReconciliationStatus.PendingReview;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
    public string? ResolutionNote { get; set; }
    public string? ResolvedByUserId { get; set; }

    public Payment DuplicatePayment { get; set; } = null!;
    public Payment PrimaryPayment { get; set; } = null!;
}
