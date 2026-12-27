using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Dtos.Coupons;
using ElectronicsStore.Api.Entities;
using System.Linq.Expressions;
using System.Reflection;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class AdminCouponsListValidityTests
{
    private static readonly DateTime Now = new(2025, 2, 2, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ToDtoNormalizesUnspecifiedCouponDatesToUtcWithoutChangingTicks()
    {
        var startsAt = new DateTime(2025, 2, 2, 10, 15, 30, DateTimeKind.Unspecified).AddTicks(1234);
        var endsAt = new DateTime(2025, 2, 3, 11, 20, 40, DateTimeKind.Unspecified).AddTicks(5678);
        var coupon = NewCoupon(startsAt, endsAt);
        var method = typeof(AdminCouponsController).GetMethod(
            "ToDto", BindingFlags.NonPublic | BindingFlags.Static);

        Assert.NotNull(method);
        var dto = Assert.IsType<AdminCouponDto>(method.Invoke(null, [coupon]));

        Assert.Equal(DateTimeKind.Utc, dto.StartsAt.Kind);
        Assert.Equal(DateTimeKind.Utc, dto.EndsAt.Kind);
        Assert.Equal(startsAt.Ticks, dto.StartsAt.Ticks);
        Assert.Equal(endsAt.Ticks, dto.EndsAt.Ticks);
    }

    [Fact]
    public void CouponEndingExactlyNowIsExpiredAndNotActive()
    {
        var coupon = NewCoupon(startsAt: Now.AddHours(-1), endsAt: Now);

        Assert.False(Predicate("active")(coupon));
        Assert.True(Predicate("expired")(coupon));
    }

    [Fact]
    public void CouponEndingAfterNowIsActiveWhenItHasAlreadyStarted()
    {
        var coupon = NewCoupon(startsAt: Now.AddHours(-1), endsAt: Now.AddTicks(1));

        Assert.True(Predicate("active")(coupon));
    }

    [Fact]
    public void CouponStartingExactlyNowIsActiveWhenItEndsLater()
    {
        var coupon = NewCoupon(startsAt: Now, endsAt: Now.AddTicks(1));

        Assert.True(Predicate("active")(coupon));
    }

    [Fact]
    public void CouponStartingAfterNowIsUpcoming()
    {
        var coupon = NewCoupon(startsAt: Now.AddTicks(1), endsAt: Now.AddHours(1));

        Assert.True(Predicate("upcoming")(coupon));
        Assert.False(Predicate("active")(coupon));
    }

    private static Func<Coupon, bool> Predicate(string validity)
    {
        var method = typeof(AdminCouponsController).GetMethod(
            "GetValidityPredicate", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        var expression = Assert.IsAssignableFrom<Expression<Func<Coupon, bool>>>(method.Invoke(null, [validity, Now]));
        return expression.Compile();
    }

    private static Coupon NewCoupon(DateTime startsAt, DateTime endsAt) => new()
    {
        Code = "BOUNDARY",
        StartsAt = startsAt,
        EndsAt = endsAt
    };
}
