namespace ElectronicsStore.Api.Entities;

/// <summary>Mã giảm giá, ví dụ GIAM100K.</summary>
public class Coupon
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DiscountType DiscountType { get; set; }
    /// <summary>Số tiền VND (FixedAmount) hoặc số phần trăm (Percent).</summary>
    public long DiscountValue { get; set; }
    /// <summary>Mức giảm tối đa khi giảm theo phần trăm.</summary>
    public long? MaxDiscountAmount { get; set; }
    /// <summary>Tổng tiền hàng tối thiểu để dùng mã.</summary>
    public long MinOrderAmount { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    /// <summary>Tổng số lượt dùng tối đa, null là không giới hạn.</summary>
    public int? UsageLimit { get; set; }
    public int UsedCount { get; set; }
    public bool IsActive { get; set; } = true;
}
