namespace ElectronicsStore.Api.Services.Reporting;

public static class ReportingTime
{
    public const string IanaVietnamTimeZoneId = "Asia/Ho_Chi_Minh";
    private const string WindowsVietnamTimeZoneId = "SE Asia Standard Time";
    private static readonly TimeZoneInfo VietnamTimeZone = ResolveVietnamTimeZone();

    public static bool TryGetVietnamDateRangeUtc(
        DateOnly from,
        DateOnly to,
        out DateTime fromUtc,
        out DateTime toExclusiveUtc)
    {
        fromUtc = default;
        toExclusiveUtc = default;
        if (to < from || to == DateOnly.MaxValue)
            return false;

        try
        {
            fromUtc = VietnamMidnightUtc(from);
            toExclusiveUtc = VietnamMidnightUtc(to.AddDays(1));
            return true;
        }
        catch (ArgumentException)
        {
            fromUtc = default;
            toExclusiveUtc = default;
            return false;
        }
    }

    public static bool TryGetVietnamDateBoundaryUtc(DateOnly date, out DateTime utc)
    {
        try
        {
            utc = VietnamMidnightUtc(date);
            return true;
        }
        catch (ArgumentException)
        {
            utc = default;
            return false;
        }
    }

    public static DateOnly ToVietnamDate(DateTime value)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, VietnamTimeZone));
    }

    private static DateTime VietnamMidnightUtc(DateOnly date)
    {
        var localMidnight = DateTime.SpecifyKind(
            date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        var utc = TimeZoneInfo.ConvertTimeToUtc(localMidnight, VietnamTimeZone);
        if (TimeZoneInfo.ConvertTimeFromUtc(utc, VietnamTimeZone) != localMidnight)
            throw new ArgumentOutOfRangeException(nameof(date), "The local date boundary is outside the supported UTC range.");
        return utc;
    }

    private static TimeZoneInfo ResolveVietnamTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(IanaVietnamTimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(WindowsVietnamTimeZoneId);
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(WindowsVietnamTimeZoneId);
        }
    }
}
