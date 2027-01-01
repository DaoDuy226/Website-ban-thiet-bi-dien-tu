using ElectronicsStore.Api.Data.Configurations;
using ElectronicsStore.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Data;

internal sealed class LoyaltyDemoSeeder(AppDbContext db, TimeProvider clock)
{
    private static readonly Reward[] Rewards =
    [
        new("WHEEL50K", "Giảm 50.000đ", 25, DiscountType.FixedAmount, 50_000, 500_000),
        new("WHEEL100K", "Giảm 100.000đ", 18, DiscountType.FixedAmount, 100_000, 1_500_000),
        new("WHEEL5P", "Giảm 5%", 12, DiscountType.Percent, 5, 1_000_000, 300_000),
        new("WHEEL10P", "Giảm 10%", 7, DiscountType.Percent, 10, 3_000_000, 500_000),
        new("WHEEL500K", "Giải đặc biệt 500.000đ", 3, DiscountType.FixedAmount, 500_000, 8_000_000)
    ];

    internal static async Task TrySeedAsync(IServiceProvider services, bool isDevelopment,
        IConfiguration configuration, CancellationToken ct)
    {
        if (!CatalogSeeder.IsEnabled(isDevelopment, configuration)) return;

        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<LoyaltyDemoSeeder>>();
        try
        {
            var seeder = scope.ServiceProvider.GetRequiredService<LoyaltyDemoSeeder>();
            await seeder.SeedAsync(ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Không thể tạo voucher vòng quay mặc định cho Development.");
        }
    }

    internal async Task SeedAsync(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await SqlAppLock.TryAcquireAsync(db, SqlAppLock.LoyaltyWheel, ct)) return;

        var prizes = await db.SpinWheelPrizes.OrderBy(prize => prize.Id).ToListAsync(ct);
        var defaults = LoyaltyConfiguration.DefaultPrizes();
        if (prizes.Count != defaults.Length || !prizes.Zip(defaults).All(pair => MatchesDefault(pair.First, pair.Second)))
        {
            return;
        }

        var codes = Rewards.Select(reward => reward.Code).ToArray();
        var coupons = await db.Coupons.Where(coupon => codes.Contains(coupon.Code)).ToListAsync(ct);
        var byCode = coupons.ToDictionary(coupon => coupon.Code, StringComparer.OrdinalIgnoreCase);
        var now = clock.GetUtcNow().UtcDateTime;

        prizes[0].Weight = 35;
        for (var index = 0; index < Rewards.Length; index++)
        {
            var reward = Rewards[index];
            if (!byCode.TryGetValue(reward.Code, out var coupon))
            {
                coupon = new Coupon
                {
                    Code = reward.Code, DiscountType = reward.DiscountType, DiscountValue = reward.Value,
                    MinOrderAmount = reward.Minimum, MaxDiscountAmount = reward.Maximum,
                    StartsAt = now, EndsAt = now.AddYears(1), IsActive = true
                };
                db.Coupons.Add(coupon);
            }
            var prize = prizes[index + 1];
            prize.Label = reward.Label;
            prize.Weight = reward.Weight;
            prize.Coupon = coupon;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static bool MatchesDefault(SpinWheelPrize prize, SpinWheelPrize fallback) =>
        prize.CouponId is null && prize.Id == fallback.Id && prize.Label == fallback.Label
        && prize.Weight == fallback.Weight && prize.ColorHex == fallback.ColorHex
        && prize.SortOrder == fallback.SortOrder && prize.IsActive == fallback.IsActive;

    private sealed record Reward(string Code, string Label, int Weight, DiscountType DiscountType, long Value,
        long Minimum, long? Maximum = null);
}
