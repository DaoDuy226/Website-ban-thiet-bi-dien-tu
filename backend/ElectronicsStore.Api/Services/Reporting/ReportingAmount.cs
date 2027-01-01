namespace ElectronicsStore.Api.Services.Reporting;

public static class ReportingAmount
{
    public static bool TryConvertToInt64(decimal amount, out long value)
    {
        if (amount < long.MinValue || amount > long.MaxValue)
        {
            value = 0;
            return false;
        }

        value = decimal.ToInt64(amount);
        return true;
    }
}
