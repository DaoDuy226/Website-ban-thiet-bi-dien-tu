using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[Collection(CouponSqlServerCollection.Name)]
public sealed class CouponCheckConstraintsSqlIntegrationTests
{
    private const string RequiredMigration = "20261230120000_AddCouponCheckConstraints";

    [CouponSqlServerFact]
    public async Task SqlServerEnforcesCouponChecksAndAcceptsNullableLimitAndZeroMaxDiscount()
    {
        var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(guard.ConnectionString.ConnectionString, sql => sql.CommandTimeout(30))
            .Options;
        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();

        try
        {
            Assert.Contains(RequiredMigration, await db.Database.GetAppliedMigrationsAsync());

            var valid = NewCoupon("VALID");
            db.Coupons.Add(valid);
            await db.SaveChangesAsync();
            Assert.True(valid.Id > 0);

            await AssertRejectedAsync(db, NewCoupon(
                "BADTIME",
                startsAt: DateTime.UtcNow.AddDays(2),
                endsAt: DateTime.UtcNow.AddDays(1)));
            await AssertRejectedAsync(db, NewCoupon("BADUSED", usedCount: -1));
            await AssertRejectedAsync(db, NewCoupon("BADLIMIT", usageLimit: 0));
            await AssertRejectedAsync(db, NewCoupon("BADCOUNTLIMIT", usedCount: 2, usageLimit: 1));
            await AssertRejectedAsync(db, NewCoupon("BADFIXED", discountValue: 0));
            await AssertRejectedAsync(db, NewCoupon("BADPERCENT0", discountType: (DiscountType)1, discountValue: 0));
            await AssertRejectedAsync(db, NewCoupon("BADPERCENT101", discountType: (DiscountType)1, discountValue: 101));
            await AssertRejectedAsync(db, NewCoupon("BADTYPE", discountType: (DiscountType)2));
            await AssertRejectedAsync(db, NewCoupon("BADMIN", minOrderAmount: -1));
            await AssertRejectedAsync(db, NewCoupon("BADMAX", maxDiscountAmount: -1));

            var nullableLimitAndZeroMaximum = NewCoupon("NULLLIMITZERO", usageLimit: null, maxDiscountAmount: 0);
            db.Coupons.Add(nullableLimitAndZeroMaximum);
            await db.SaveChangesAsync();
            Assert.Equal(0, nullableLimitAndZeroMaximum.MaxDiscountAmount);
            Assert.Null(nullableLimitAndZeroMaximum.UsageLimit);
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }

    private static async Task AssertRejectedAsync(AppDbContext db, Coupon coupon)
    {
        db.Coupons.Add(coupon);
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains(
            GetSqlException(exception).Errors.Cast<SqlError>(),
            error => error.Number == 547);
        db.ChangeTracker.Clear();
    }

    private static SqlException GetSqlException(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlException)
            {
                return sqlException;
            }
        }

        throw new Xunit.Sdk.XunitException("SQL Server constraint rejection did not include a SqlException.");
    }

    private static Coupon NewCoupon(
        string suffix,
        DateTime? startsAt = null,
        DateTime? endsAt = null,
        DiscountType discountType = DiscountType.FixedAmount,
        long discountValue = 100,
        long? maxDiscountAmount = null,
        long minOrderAmount = 0,
        int? usageLimit = 10,
        int usedCount = 0)
    {
        var codeSuffix = suffix.Length <= 14 ? suffix : suffix[..14];
        return new Coupon
        {
            Code = $"CK-{codeSuffix}-{Guid.NewGuid():N}".ToUpperInvariant(),
            DiscountType = discountType,
            DiscountValue = discountValue,
            MaxDiscountAmount = maxDiscountAmount,
            MinOrderAmount = minOrderAmount,
            StartsAt = startsAt ?? DateTime.UtcNow.AddHours(-1),
            EndsAt = endsAt ?? DateTime.UtcNow.AddDays(1),
            UsageLimit = usageLimit,
            UsedCount = usedCount,
            IsActive = true
        };
    }
}
