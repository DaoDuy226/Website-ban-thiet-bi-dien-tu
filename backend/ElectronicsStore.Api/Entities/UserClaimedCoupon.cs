namespace ElectronicsStore.Api.Entities;

public sealed class UserClaimedCoupon
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int CouponId { get; set; }
    public Coupon Coupon { get; set; } = null!;
    public string Source { get; set; } = string.Empty;
    public bool IsUsed { get; set; }
    public DateTime ClaimedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}
