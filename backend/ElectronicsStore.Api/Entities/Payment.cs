namespace ElectronicsStore.Api.Entities;

/// <summary>Một lần thanh toán online (VNPay) cho đơn hàng. Một đơn có thể có nhiều lần (thử lại khi lỗi/hết hạn).</summary>
public class Payment
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string Provider { get; set; } = "vnpay";
    public PaymentAttemptStatus Status { get; set; } = PaymentAttemptStatus.Pending;
    public bool IsPrimary { get; set; }
    public long Amount { get; set; }

    /// <summary>Mã giao dịch gửi sang VNPay (vnp_TxnRef), duy nhất.</summary>
    public string TxnRef { get; set; } = string.Empty;
    /// <summary>Mã giao dịch VNPay trả về (vnp_TransactionNo).</summary>
    public string? ProviderTransactionNo { get; set; }
    public string? ResponseCode { get; set; }
    public string? PaymentUrl { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
    public DateTime? PaidAt { get; set; }

    public Order Order { get; set; } = null!;
    public ICollection<PaymentReconciliationCase> DuplicateReconciliationCases { get; set; } = [];
    public ICollection<PaymentReconciliationCase> PrimaryReconciliationCases { get; set; } = [];
    public ICollection<CancelledOrderPaymentReconciliation> CancelledOrderPaymentReconciliations { get; set; } = [];
}
