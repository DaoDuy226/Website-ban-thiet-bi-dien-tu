namespace ElectronicsStore.Api.Entities;

public sealed class UserSpinLog
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateOnly SpinDateVn { get; set; }
    public int PrizeId { get; set; }
    public int? CouponId { get; set; }
    public string? CouponCode { get; set; }
    public DateTime SpunAt { get; set; }
}
