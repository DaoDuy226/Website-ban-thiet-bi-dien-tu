using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Loyalty;

public sealed record ClaimedCouponDto(int Id, int CouponId, string CouponCode, string Source,
    bool IsUsed, DateTime ClaimedAt, DateTime ExpiresAt, string Status);

public sealed record LoyaltyProfileDto(string Tier, long TotalSpent, string? NextTier,
    long AmountToNextTier, decimal ProgressPercent, bool FreeShippingUnlocked,
    bool CanSpinToday, IReadOnlyList<ClaimedCouponDto> ClaimedCoupons);

public sealed record WheelPrizeDto(int Id, string Label, string ColorHex);

public sealed record WheelDto(IReadOnlyList<WheelPrizeDto> Prizes, bool CanSpinToday, DateTime NextSpinAtUtc);

public sealed record WheelSpinDto(int PrizeIndex, string PrizeLabel, string? CouponCode,
    IReadOnlyList<WheelPrizeDto> Prizes, DateTime NextSpinAtUtc, int? WalletClaimId);

public sealed record AdminWheelPrizeDto(int Id, string Label, int Weight, int? CouponId,
    string? CouponCode, string ColorHex, int SortOrder, bool IsActive);

public sealed record UpdateWheelRequest([Required, MinLength(1), MaxLength(8)] List<UpdateWheelPrizeRequest> Prizes);

public sealed record UpdateWheelPrizeRequest(
    [Range(1, int.MaxValue)] int Id,
    [Required, StringLength(100)] string Label,
    [Range(1, int.MaxValue)] int Weight,
    [Range(1, int.MaxValue)] int? CouponId,
    [Required, RegularExpression("^#[0-9a-fA-F]{6}$")] string ColorHex,
    [Range(0, int.MaxValue)] int SortOrder,
    bool IsActive);
