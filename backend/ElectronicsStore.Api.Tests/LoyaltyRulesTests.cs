using ElectronicsStore.Api.Services;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class LoyaltyRulesTests
{
    [Theory]
    [InlineData(0, "Bronze", "Silver", 5_000_000, false)]
    [InlineData(4_999_999, "Bronze", "Silver", 1, false)]
    [InlineData(5_000_000, "Silver", "Gold", 10_000_000, false)]
    [InlineData(14_999_999, "Silver", "Gold", 1, false)]
    [InlineData(15_000_000, "Gold", "Platinum", 20_000_000, true)]
    [InlineData(34_999_999, "Gold", "Platinum", 1, true)]
    [InlineData(35_000_000, "Platinum", null, 0, true)]
    [InlineData(4_000_000_000, "Platinum", null, 0, true)]
    public void TierUsesDeliveredSpendingThresholds(long spent, string name, string? next, long left, bool freeShipping)
    {
        var result = LoyaltyService.GetTier(spent);
        Assert.Equal(name, result.Name);
        Assert.Equal(next, result.Next);
        Assert.Equal(left, result.AmountToNext);
        Assert.Equal(freeShipping, result.FreeShipping);
        Assert.Equal(next is null ? 100m : left == 1 ? 99.99m : 0m, result.Progress);
    }

    [Fact]
    public void ProgressIsRelativeToTheCurrentTier()
    {
        Assert.Equal(50m, LoyaltyService.GetTier(10_000_000).Progress);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(6, 1)]
    [InlineData(7, 2)]
    public void WeightedDrawMapsToTheExpectedIndex(long draw, int expected)
    {
        Assert.Equal(expected, LoyaltyService.SelectPrizeIndex([2, 5, 1], draw));
    }

    [Fact]
    public void VietnamDayChangesAtSeventeenHundredUtc()
    {
        var boundary = new DateTime(2026, 12, 31, 17, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateOnly(2026, 12, 31), LoyaltyService.GetSpinDate(boundary.AddTicks(-1)));
        Assert.Equal(new DateOnly(2027, 1, 1), LoyaltyService.GetSpinDate(boundary));
    }
}
