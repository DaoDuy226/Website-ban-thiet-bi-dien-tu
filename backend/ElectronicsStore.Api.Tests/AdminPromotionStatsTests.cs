using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Services.Reporting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class AdminPromotionStatsTests
{
    [Theory]
    [InlineData("not-a-date", "2025-01-31")]
    [InlineData("2025-02-02", "2025-02-01")]
    [InlineData("2025-02-02T00:00:01Z", "2025-02-02T00:00:00Z")]
    public async Task InvalidDateRangeReturnsBadRequestWithoutQueryingDatabase(string from, string to)
    {
        await using var db = new AppDbContext(new DbContextOptions<AppDbContext>());
        var controller = new AdminCouponsController(db);

        var result = await controller.PromotionStatistics(from, to, CancellationToken.None);

        var response = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, response.StatusCode);
    }

    [Fact]
    public void SameStartAndEndDayIsAccepted()
    {
        var from = Parse("2025-02-02", isUpper: false);
        var to = Parse("2025-02-02", isUpper: true);

        Assert.False(IsInvalidRange("2025-02-02", from, "2025-02-02", to));
        Assert.Equal(new DateTime(2025, 2, 2, 0, 0, 0, DateTimeKind.Utc), from);
        Assert.Equal(new DateTime(2025, 2, 3, 0, 0, 0, DateTimeKind.Utc), to);
    }

    [Fact]
    public void EqualDateTimeFromAndToIsAccepted()
    {
        const string value = "2025-02-02T10:15:30Z";
        var from = Parse(value, isUpper: false);
        var to = Parse(value, isUpper: true);

        Assert.False(IsInvalidRange(value, from, value, to));
        Assert.Equal(from, to);
    }

    [Fact]
    public void DateTimeWithOffsetIsNormalizedToUtc()
    {
        var parsed = Parse("2025-02-02T10:15:30+05:30", isUpper: false);

        Assert.Equal(new DateTime(2025, 2, 2, 4, 45, 30, DateTimeKind.Utc), parsed);
    }

    [Fact]
    public void MaximumPositiveFourteenHourOffsetIsNormalizedToUtc()
    {
        var parsed = Parse("2025-02-02T10:15:30+14:00", isUpper: false);

        Assert.Equal(new DateTime(2025, 2, 1, 20, 15, 30, DateTimeKind.Utc), parsed);
    }

    [Fact]
    public void MaximumNegativeFourteenHourOffsetIsNormalizedToUtc()
    {
        var parsed = Parse("2025-02-02T10:15:30-14:00", isUpper: false);

        Assert.Equal(new DateTime(2025, 2, 3, 0, 15, 30, DateTimeKind.Utc), parsed);
    }

    [Fact]
    public void DateTimeWithoutOffsetIsInterpretedAsUtc()
    {
        var parsed = Parse("2025-02-02T10:15:30", isUpper: false);

        Assert.Equal(new DateTime(2025, 2, 2, 10, 15, 30, DateTimeKind.Utc), parsed);
    }

    [Fact]
    public void MaximumDateIsRejectedAsInclusiveUpperDay()
    {
        Assert.False(TryParse("9999-12-31", isUpper: true, out _));
        Assert.True(TryParse("9999-12-31", isUpper: false, out var from));
        Assert.Equal(new DateTime(9999, 12, 31, 0, 0, 0, DateTimeKind.Utc), from);
    }

    [Fact]
    public void ReversedDateRangeIsRejected()
    {
        var from = Parse("2025-02-03", isUpper: false);
        var to = Parse("2025-02-02", isUpper: true);

        Assert.True(IsInvalidRange("2025-02-03", from, "2025-02-02", to));
    }

    [Theory]
    [InlineData("2025/02/02")]
    [InlineData("02-02-2025")]
    [InlineData("2025-02-02 10:15:30")]
    [InlineData("2025-02-02T10:15:30+0530")]
    [InlineData("2025-02-02T10:15:30+99:99")]
    [InlineData("2025-02-02T10:15:30+14:30")]
    public void NonIsoDateTimeFormatsAreRejected(string value)
    {
        Assert.False(TryParse(value, isUpper: false, out _));
    }

    [Fact]
    public void PromotionStatsFromDateUsesVietnamMidnightConvertedToUtc()
    {
        Assert.True(TryParsePromotionStats("2026-12-24", isUpper: false, out var parsed));

        Assert.Equal(new DateTime(2026, 12, 23, 17, 0, 0, DateTimeKind.Utc), parsed);
    }

    [Fact]
    public void PromotionStatsToDateUsesNextVietnamMidnightAsExclusiveUtcBoundary()
    {
        Assert.True(TryParsePromotionStats("2026-12-24", isUpper: true, out var parsed));

        Assert.Equal(new DateTime(2026, 12, 24, 17, 0, 0, DateTimeKind.Utc), parsed);
    }

    [Fact]
    public void PromotionStatsSameVietnamDateRangeIsAccepted()
    {
        Assert.True(TryParsePromotionStats("2026-12-24", isUpper: false, out var from));
        Assert.True(TryParsePromotionStats("2026-12-24", isUpper: true, out var to));

        Assert.False(IsInvalidRange("2026-12-24", from, "2026-12-24", to));
        Assert.Equal(new DateTime(2026, 12, 23, 17, 0, 0, DateTimeKind.Utc), from);
        Assert.Equal(new DateTime(2026, 12, 24, 17, 0, 0, DateTimeKind.Utc), to);
    }

    [Fact]
    public void DashboardVietnamDateRangeUsesInclusiveStartAndExclusiveEndBoundaries()
    {
        Assert.True(ReportingTime.TryGetVietnamDateRangeUtc(
            new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 24), out var from, out var to));

        Assert.Equal(new DateTime(2026, 12, 22, 17, 0, 0, DateTimeKind.Utc), from);
        Assert.Equal(new DateTime(2026, 12, 24, 17, 0, 0, DateTimeKind.Utc), to);
    }

    [Fact]
    public async Task PromotionStatsRejectsEqualDateTimeRangeAsEmptyHalfOpenInterval()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().Options);
        var result = await new AdminCouponsController(db).PromotionStatistics(
            "2026-12-24T10:15:30Z", "2026-12-24T10:15:30Z", CancellationToken.None);

        var problem = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Equal("VALIDATION_ERROR", Assert.IsAssignableFrom<ProblemDetails>(problem.Value).Extensions["code"]);
    }

    [Fact]
    public void ReportingAmountConversionRejectsValuesOutsideIntegerVndRange()
    {
        Assert.True(ReportingAmount.TryConvertToInt64(long.MaxValue, out var maximum));
        Assert.Equal(long.MaxValue, maximum);
        Assert.True(ReportingAmount.TryConvertToInt64(long.MinValue, out var minimum));
        Assert.Equal(long.MinValue, minimum);
        Assert.False(ReportingAmount.TryConvertToInt64((decimal)long.MaxValue + 1m, out _));
        Assert.False(ReportingAmount.TryConvertToInt64((decimal)long.MinValue - 1m, out _));
    }

    [Fact]
    public void PromotionStatsIsoDateTimeWithOffsetNormalizesToUtc()
    {
        Assert.True(TryParsePromotionStats("2026-12-24T10:15:30+05:30", isUpper: false, out var parsed));

        Assert.Equal(new DateTime(2026, 12, 24, 4, 45, 30, DateTimeKind.Utc), parsed);
    }

    [Fact]
    public void PromotionStatsIsoDateTimeWithoutOffsetIsInterpretedAsUtc()
    {
        Assert.True(TryParsePromotionStats("2026-12-24T10:15:30", isUpper: false, out var parsed));

        Assert.Equal(new DateTime(2026, 12, 24, 10, 15, 30, DateTimeKind.Utc), parsed);
    }

    [Fact]
    public void PromotionStatsReversedDateRangeIsRejected()
    {
        Assert.True(TryParsePromotionStats("2026-12-25", isUpper: false, out var from));
        Assert.True(TryParsePromotionStats("2026-12-24", isUpper: true, out var to));

        Assert.True(IsInvalidRange("2026-12-25", from, "2026-12-24", to));
    }

    [Theory]
    [InlineData("2026-02-30", false)]
    [InlineData("0001-01-01", false)]
    [InlineData("9999-12-31", true)]
    public void PromotionStatsInvalidOrOutOfRangeDateIsRejectedSafely(string value, bool isUpper)
    {
        Assert.False(TryParsePromotionStats(value, isUpper, out var parsed));
        Assert.Null(parsed);
    }

    [Fact]
    public void PromotionStatsMaximumDateIsSafeAsLowerBoundary()
    {
        Assert.True(TryParsePromotionStats("9999-12-31", isUpper: false, out var parsed));

        Assert.Equal(new DateTime(9999, 12, 30, 17, 0, 0, DateTimeKind.Utc), parsed);
    }

    private static bool TryParsePromotionStats(string? value, bool isUpper, out DateTime? result)
    {
        var method = typeof(AdminCouponsController).GetMethod(
            "TryParsePromotionStatsRange", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        object?[] parameters = [value, isUpper, null];
        var success = Assert.IsType<bool>(method.Invoke(null, parameters));
        result = (DateTime?)parameters[2];
        return success;
    }

    private static DateTime? Parse(string value, bool isUpper)
    {
        Assert.True(TryParse(value, isUpper, out var result));
        return result;
    }

    private static bool TryParse(string value, bool isUpper, out DateTime? result)
    {
        var method = typeof(AdminCouponsController).GetMethod("TryParseRange", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        object?[] parameters = [value, isUpper, null];
        var success = Assert.IsType<bool>(method.Invoke(null, parameters));
        result = (DateTime?)parameters[2];
        return success;
    }

    private static bool IsInvalidRange(string? from, DateTime? fromUtc, string? to, DateTime? toExclusiveUtc)
    {
        var method = typeof(AdminCouponsController).GetMethod("HasInvalidRange", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        return Assert.IsType<bool>(method.Invoke(null, [from, fromUtc, to, toExclusiveUtc]));
    }
}
