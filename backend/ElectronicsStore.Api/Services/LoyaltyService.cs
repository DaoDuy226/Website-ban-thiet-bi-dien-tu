using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Data.Configurations;
using ElectronicsStore.Api.Dtos.Loyalty;
using ElectronicsStore.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Services;

public sealed class LoyaltyService(AppDbContext db, TimeProvider clock)
{
    private const string NoPrizeLabel = "Chúc bạn may mắn lần sau";
    private static readonly TimeZoneInfo VietnamTime = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public async Task<LoyaltyProfileDto> GetProfileAsync(string userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var totalSpent = await GetDeliveredSpendingAsync(db, userId, ct);
        var tier = GetTier(totalSpent);
        var claims = await db.UserClaimedCoupons.AsNoTracking()
            .Where(claim => claim.UserId == userId)
            .OrderByDescending(claim => claim.ClaimedAt).ThenByDescending(claim => claim.Id)
            .Select(claim => new ClaimedCouponDto(claim.Id, claim.CouponId, claim.Coupon.Code,
                claim.Source, claim.IsUsed, claim.ClaimedAt,
                claim.ExpiresAt < claim.Coupon.EndsAt ? claim.ExpiresAt : claim.Coupon.EndsAt,
                claim.IsUsed ? "Used" : claim.ExpiresAt <= now || claim.Coupon.EndsAt <= now
                    ? "Expired"
                    : !claim.Coupon.IsActive || claim.Coupon.StartsAt > now
                        || claim.Coupon.UsedCount == int.MaxValue
                        || (claim.Coupon.UsageLimit != null && claim.Coupon.UsedCount >= claim.Coupon.UsageLimit)
                        ? "Unavailable" : "Unused"))
            .ToListAsync(ct);

        return new(tier.Name, totalSpent, tier.Next, tier.AmountToNext, tier.Progress,
            tier.FreeShipping, !await HasSpunAsync(userId, GetSpinDate(now), ct), claims);
    }

    public async Task<WheelDto> GetWheelAsync(string userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var date = GetSpinDate(now);
        var prizes = await LoadActivePrizesAsync(now, ct);
        return new(prizes.Select(prize => prize.Display).ToArray(),
            !await HasSpunAsync(userId, date, ct), GetNextSpinAtUtc(date));
    }

    public async Task<WheelSpinDto> SpinAsync(string userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var date = GetSpinDate(now);
        if (await HasSpunAsync(userId, date, ct))
        {
            throw AlreadySpun();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var prizes = await LoadActivePrizesAsync(now, ct);
        if (prizes.Length == 0)
        {
            throw new LoyaltyException(409, "WHEEL_UNAVAILABLE", "Vòng quay hiện không có ô đang bật.");
        }

        var candidates = prizes.Select((prize, index) => (Prize: prize, Index: index)).ToArray();
        if (prizes.Any(prize => prize.AvailableCoupon is not null)
            && GetTier(await GetDeliveredSpendingAsync(db, userId, ct)).Name == "Platinum")
        {
            candidates = candidates.Where(candidate => candidate.Prize.AvailableCoupon is not null).ToArray();
        }
        var weights = candidates.Select(candidate => candidate.Prize.Weight).ToArray();
        var draw = Random.Shared.NextInt64(weights.Sum(weight => (long)weight));
        var (selected, index) = candidates[SelectPrizeIndex(weights, draw)];
        var coupon = selected.AvailableCoupon;
        db.UserSpinLogs.Add(new UserSpinLog
        {
            UserId = userId, SpinDateVn = date, PrizeId = selected.Display.Id,
            CouponId = coupon?.Id, CouponCode = coupon?.Code, SpunAt = now
        });
        var claim = coupon is null ? null : new UserClaimedCoupon
        {
            UserId = userId, CouponId = coupon.Id, Source = "SpinWheel", ClaimedAt = now, ExpiresAt = coupon.EndsAt
        };
        if (claim is not null)
        {
            db.UserClaimedCoupons.Add(claim);
        }

        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException error) when (DbErrors.Violates(error, LoyaltyConfiguration.DailySpinIndex))
        {
            throw AlreadySpun();
        }
        catch (DbUpdateException error) when (DbErrors.Violates(error, "FK_UserClaimedCoupons_Coupons_CouponId"))
        {
            throw new LoyaltyException(409, "WHEEL_COUPON_CHANGED", "Mã thưởng vừa thay đổi. Vui lòng thử quay lại.");
        }

        return new(index, selected.Display.Label, coupon?.Code,
            prizes.Select(prize => prize.Display).ToArray(), GetNextSpinAtUtc(date), claim?.Id);
    }

    public async Task<IReadOnlyList<AdminWheelPrizeDto>> GetAdminPrizesAsync(CancellationToken ct) =>
        await db.SpinWheelPrizes.AsNoTracking().OrderBy(prize => prize.SortOrder).ThenBy(prize => prize.Id)
            .Select(prize => new AdminWheelPrizeDto(prize.Id, prize.Label, prize.Weight, prize.CouponId,
                prize.Coupon == null ? null : prize.Coupon.Code, prize.ColorHex, prize.SortOrder, prize.IsActive))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AdminWheelPrizeDto>> UpdatePrizesAsync(UpdateWheelRequest request, CancellationToken ct)
    {
        if (request.Prizes.Any(prize => prize is null)
            || request.Prizes.Select(prize => prize.Id).Distinct().Count() != request.Prizes.Count)
        {
            throw new LoyaltyException(400, "INVALID_WHEEL_PRIZES", "Danh sách ô thưởng thiếu dữ liệu hoặc trùng mã ô.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await SqlAppLock.TryAcquireAsync(db, SqlAppLock.LoyaltyWheel, ct))
        {
            throw new LoyaltyException(409, "WHEEL_UPDATE_BUSY", "Vòng quay đang được cập nhật. Vui lòng thử lại.");
        }

        var prizes = await db.SpinWheelPrizes.ToDictionaryAsync(prize => prize.Id, ct);
        if (request.Prizes.Any(prize => !prizes.ContainsKey(prize.Id)))
        {
            throw new LoyaltyException(404, "WHEEL_PRIZE_NOT_FOUND", "Không tìm thấy ô thưởng cần cập nhật.");
        }

        var couponIds = request.Prizes.Select(prize => prize.CouponId).OfType<int>().Distinct().ToArray();
        if (couponIds.Length > 0 && await db.Coupons.CountAsync(coupon => couponIds.Contains(coupon.Id), ct) != couponIds.Length)
        {
            throw new LoyaltyException(400, "WHEEL_COUPON_NOT_FOUND", "Có mã giảm giá đã bị xóa hoặc không tồn tại.");
        }

        foreach (var change in request.Prizes)
        {
            var prize = prizes[change.Id];
            prize.Label = change.Label.Trim();
            prize.Weight = change.Weight;
            prize.CouponId = change.CouponId;
            prize.ColorHex = change.ColorHex;
            prize.SortOrder = change.SortOrder;
            prize.IsActive = change.IsActive;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (DbErrors.Violates(error, "FK_SpinWheelPrizes_Coupons_CouponId"))
        {
            throw new LoyaltyException(409, "WHEEL_COUPON_CHANGED", "Mã giảm giá vừa thay đổi. Vui lòng tải lại.");
        }

        var updated = await GetAdminPrizesAsync(ct);
        await transaction.CommitAsync(ct);
        return updated;
    }

    private async Task<ActivePrize[]> LoadActivePrizesAsync(DateTime now, CancellationToken ct)
    {
        var prizes = await db.SpinWheelPrizes.AsNoTracking().Include(prize => prize.Coupon)
            .Where(prize => prize.IsActive).OrderBy(prize => prize.SortOrder).ThenBy(prize => prize.Id)
            .ToListAsync(ct);
        return prizes.Select(prize =>
        {
            var coupon = prize.Coupon;
            var available = coupon is { IsActive: true } && coupon.StartsAt <= now && coupon.EndsAt > now
                && coupon.UsedCount < int.MaxValue
                && (coupon.UsageLimit is null || coupon.UsedCount < coupon.UsageLimit);
            var label = prize.CouponId is not null && !available ? NoPrizeLabel : prize.Label;
            return new ActivePrize(new WheelPrizeDto(prize.Id, label, prize.ColorHex),
                prize.Weight, available ? coupon : null);
        }).ToArray();
    }

    private Task<bool> HasSpunAsync(string userId, DateOnly date, CancellationToken ct) =>
        db.UserSpinLogs.AnyAsync(log => log.UserId == userId && log.SpinDateVn == date, ct);

    internal static DateOnly GetSpinDate(DateTime nowUtc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, VietnamTime));

    private static DateTime GetNextSpinAtUtc(DateOnly date) =>
        TimeZoneInfo.ConvertTimeToUtc(date.AddDays(1).ToDateTime(TimeOnly.MinValue), VietnamTime);

    internal static Task<long> GetDeliveredSpendingAsync(AppDbContext db, string userId, CancellationToken ct) =>
        db.Orders.Where(order => order.UserId == userId && order.OrderStatus == OrderStatus.Delivered)
            .SumAsync(order => order.TotalAmount, ct);

    internal static TierProgress GetTier(long totalSpent)
    {
        var (name, next, lower, upper) = totalSpent switch
        {
            < 5_000_000 => ("Bronze", "Silver", 0L, 5_000_000L),
            < 15_000_000 => ("Silver", "Gold", 5_000_000L, 15_000_000L),
            < 35_000_000 => ("Gold", "Platinum", 15_000_000L, 35_000_000L),
            _ => ("Platinum", (string?)null, 35_000_000L, 35_000_000L)
        };
        return new(name, next, next is null ? 0 : upper - totalSpent,
            next is null ? 100 : Math.Floor((totalSpent - lower) * 10_000m / (upper - lower)) / 100m,
            lower >= 15_000_000);
    }

    internal static int SelectPrizeIndex(IReadOnlyList<int> weights, long draw)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(draw);
        for (var index = 0; index < weights.Count; index++)
        {
            if (draw < weights[index])
            {
                return index;
            }

            draw -= weights[index];
        }

        throw new ArgumentOutOfRangeException(nameof(draw));
    }

    private static LoyaltyException AlreadySpun() =>
        new(409, "ALREADY_SPUN_TODAY", "Bạn đã quay trong ngày hôm nay.");

    private sealed record ActivePrize(WheelPrizeDto Display, int Weight, Coupon? AvailableCoupon);
    internal sealed record TierProgress(string Name, string? Next, long AmountToNext, decimal Progress, bool FreeShipping);
}

public sealed class LoyaltyException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
