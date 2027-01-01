namespace ElectronicsStore.Api.Entities;

public sealed class SpinWheelPrize
{
    public int Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public int Weight { get; set; }
    public int? CouponId { get; set; }
    public string ColorHex { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public Coupon? Coupon { get; set; }
}
