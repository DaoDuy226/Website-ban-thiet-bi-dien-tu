using Xunit;

namespace ElectronicsStore.Api.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class CouponSqlServerCollection
{
    public const string Name = "Coupon SQL Server integration tests";
}
