using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Coupons;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Checkout;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Collections.Concurrent;
using System.Data.Common;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[AttributeUsage(AttributeTargets.Method)]
public sealed class CouponSqlServerFactAttribute : FactAttribute
{
    public CouponSqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING")))
        {
            Skip = "Requires the isolated ElectronicsStore_CouponTests database via COUPON_TEST_CONNECTION_STRING.";
        }
    }
}

[Collection(CouponSqlServerCollection.Name)]
public sealed class CouponCrudConcurrencyTests
{
    [Fact]
    public async Task PatchMissingIsActiveReturnsValidationError()
    {
        await using var db = NewUnconfiguredContext();
        var controller = new AdminCouponsController(db);

        var result = await controller.SetStatus(1, new AdminCouponStatusRequest(null), CancellationToken.None);

        AssertValidationError(result, "isActive");
    }

    [Fact]
    public async Task PatchNullIsActiveReturnsValidationError()
    {
        await using var db = NewUnconfiguredContext();
        var controller = new AdminCouponsController(db);

        var result = await controller.SetStatus(1, new AdminCouponStatusRequest(IsActive: null), CancellationToken.None);

        AssertValidationError(result, "isActive");
    }

    [CouponSqlServerFact]
    public async Task PatchFalseUpdatesOnlyCouponStatus()
    {
        await using var scope = await OpenTestDatabaseAsync();
        var coupon = NewCoupon(usedCount: 2, usageLimit: 8);
        scope.Db.Coupons.Add(coupon);
        await scope.Db.SaveChangesAsync();

        var result = await new AdminCouponsController(scope.Db)
            .SetStatus(coupon.Id, new AdminCouponStatusRequest(false), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var stored = await scope.Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id);
        Assert.False(stored.IsActive);
        Assert.Equal(coupon.Code, stored.Code);
        Assert.Equal(2, stored.UsedCount);
        Assert.Equal(8, stored.UsageLimit);
    }

    [CouponSqlServerFact]
    public async Task PatchTrueUpdatesOnlyCouponStatus()
    {
        await using var scope = await OpenTestDatabaseAsync();
        var coupon = NewCoupon(isActive: false);
        scope.Db.Coupons.Add(coupon);
        await scope.Db.SaveChangesAsync();

        var result = await new AdminCouponsController(scope.Db)
            .SetStatus(coupon.Id, new AdminCouponStatusRequest(true), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var stored = await scope.Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id);
        Assert.True(stored.IsActive);
        Assert.Equal(coupon.Code, stored.Code);
    }

    [CouponSqlServerFact]
    public async Task UpdateCanLowerUsageLimitWhenCurrentUsageFits()
    {
        await using var scope = await OpenTestDatabaseAsync();
        var coupon = NewCoupon(usedCount: 3, usageLimit: 10);
        scope.Db.Coupons.Add(coupon);
        await scope.Db.SaveChangesAsync();

        var result = await new AdminCouponsController(scope.Db)
            .Update(coupon.Id, RequestFrom(coupon, usageLimit: 4), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        var stored = await scope.Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id);
        Assert.Equal(3, stored.UsedCount);
        Assert.Equal(4, stored.UsageLimit);
    }

    [CouponSqlServerFact]
    public async Task UpdateRejectsUsageLimitBelowCurrentUsageWithConflict()
    {
        await using var scope = await OpenTestDatabaseAsync();
        var coupon = NewCoupon(usedCount: 5, usageLimit: 10);
        scope.Db.Coupons.Add(coupon);
        await scope.Db.SaveChangesAsync();

        var result = await new AdminCouponsController(scope.Db)
            .Update(coupon.Id, RequestFrom(coupon, usageLimit: 4), CancellationToken.None);

        var response = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status409Conflict, response.StatusCode);
        var problem = Assert.IsAssignableFrom<ProblemDetails>(response.Value);
        Assert.Equal("COUPON_USAGE_LIMIT_CONFLICT", problem.Extensions["code"]);
        var stored = await scope.Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id);
        Assert.Equal(5, stored.UsedCount);
        Assert.Equal(10, stored.UsageLimit);
    }

    [CouponSqlServerFact]
    public async Task UpdateAcceptsUnlimitedUsageLimit()
    {
        await using var scope = await OpenTestDatabaseAsync();
        var coupon = NewCoupon(usedCount: 12, usageLimit: 15);
        scope.Db.Coupons.Add(coupon);
        await scope.Db.SaveChangesAsync();

        var result = await new AdminCouponsController(scope.Db)
            .Update(coupon.Id, RequestFrom(coupon, usageLimit: null), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        var stored = await scope.Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id);
        Assert.Equal(12, stored.UsedCount);
        Assert.Null(stored.UsageLimit);
    }

    [CouponSqlServerFact]
    public async Task ConsumeWinsFirstAndPutWaitsForSqlServerLockThenReturnsConflict()
    {
        var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        var options = TestOptions(guard);
        var coupon = NewCoupon(usedCount: 3, usageLimit: 10);
        int couponId;

        await using (var seedDb = new AppDbContext(options))
        {
            seedDb.Coupons.Add(coupon);
            await seedDb.SaveChangesAsync();
            couponId = coupon.Id;
        }

        try
        {
            var interceptor = new CouponUsageLimitUpdateInterceptor();
            await using var updateDb = new AppDbContext(TestOptions(guard, interceptor));
            var updateController = new AdminCouponsController(updateDb);
            var updateTask = updateController.Update(
                couponId, RequestFrom(coupon, usageLimit: 3), CancellationToken.None);

            try
            {
                // Hold PUT immediately before its real SQL command. Its earlier existence and duplicate checks have completed.
                var updateExecution = await interceptor.WaitForUsageLimitUpdateAsync();
                Assert.Equal("NonQueryExecutingAsync", updateExecution.Callback);

                await using var consumeDb = new AppDbContext(options);
                await using var consumeTransaction = await consumeDb.Database.BeginTransactionAsync();
                var consumeService = new CheckoutPricingService(consumeDb);
                var consumeSucceeded = await consumeService.TryConsumeAsync(
                    QuoteFrom(coupon), DateTime.UtcNow, CancellationToken.None);
                Assert.True(consumeSucceeded);

                var consumeSqlConnection = Assert.IsType<SqlConnection>(consumeDb.Database.GetDbConnection());
                var consumingSessionId = consumeSqlConnection.ServerProcessId;

                interceptor.ReleaseUpdate();
                await WaitForSqlLockWaitAsync(guard, updateExecution.SessionId, consumingSessionId);
                Assert.False(updateTask.IsCompleted);
                await consumeTransaction.CommitAsync();

                var updateResult = await updateTask.WaitAsync(TimeSpan.FromSeconds(30));
                var conflict = Assert.IsType<ObjectResult>(updateResult.Result);
                Assert.Equal(StatusCodes.Status409Conflict, conflict.StatusCode);
                var problem = Assert.IsAssignableFrom<ProblemDetails>(conflict.Value);
                Assert.Equal("COUPON_USAGE_LIMIT_CONFLICT", problem.Extensions["code"]);
            }
            catch
            {
                interceptor.ReleaseUpdate();
                try
                {
                    await updateTask.WaitAsync(TimeSpan.FromSeconds(30));
                }
                catch
                {
                    // Preserve the original synchronization/assertion failure.
                }
                throw;
            }

            await using var verifyDb = new AppDbContext(options);
            var stored = await verifyDb.Coupons.AsNoTracking().SingleAsync(c => c.Id == couponId);
            Assert.Equal(4, stored.UsedCount);
            Assert.Equal(10, stored.UsageLimit);
        }
        finally
        {
            await using var cleanupDb = new AppDbContext(options);
            await cleanupDb.Coupons.Where(c => c.Id == couponId).ExecuteDeleteAsync();
        }
    }

    [CouponSqlServerFact]
    public async Task PutWinsFirstAndSubsequentConsumeIsRejectedByNewUsageLimit()
    {
        var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        var options = TestOptions(guard);
        var coupon = NewCoupon(usedCount: 3, usageLimit: 10);

        await using var db = new AppDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.Coupons.Add(coupon);
        await db.SaveChangesAsync();

        var updateResult = await new AdminCouponsController(db)
            .Update(coupon.Id, RequestFrom(coupon, usageLimit: 3), CancellationToken.None);
        Assert.IsType<OkObjectResult>(updateResult.Result);

        var updatedCoupon = await db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id);
        Assert.Equal(3, updatedCoupon.UsageLimit);
        Assert.Equal(3, updatedCoupon.UsedCount);

        var consumeSucceeded = await new CheckoutPricingService(db).TryConsumeAsync(
            QuoteFrom(updatedCoupon), DateTime.UtcNow, CancellationToken.None);
        Assert.False(consumeSucceeded);

        var finalCoupon = await db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id);
        Assert.Equal(3, finalCoupon.UsedCount);
        Assert.Equal(3, finalCoupon.UsageLimit);
        await transaction.RollbackAsync();
    }

    private static void AssertValidationError(IActionResult result, string field)
    {
        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, response.StatusCode);
        var problem = Assert.IsType<ValidationProblemDetails>(response.Value);
        Assert.Equal("VALIDATION_ERROR", problem.Extensions["code"]);
        Assert.Contains(field, problem.Errors.Keys);
    }

    private static AppDbContext NewUnconfiguredContext() => new(new DbContextOptions<AppDbContext>());

    private static Coupon NewCoupon(int usedCount = 0, int? usageLimit = 20, bool isActive = true)
    {
        var now = DateTime.UtcNow;
        return new Coupon
        {
            Code = $"TEST-{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
            DiscountType = DiscountType.FixedAmount,
            DiscountValue = 100,
            MinOrderAmount = 0,
            StartsAt = now.AddHours(-1),
            EndsAt = now.AddDays(2),
            UsageLimit = usageLimit,
            UsedCount = usedCount,
            IsActive = isActive
        };
    }

    private static AdminCouponRequest RequestFrom(Coupon coupon, int? usageLimit) => new(
        coupon.Code,
        coupon.Description,
        coupon.DiscountType,
        coupon.DiscountValue,
        coupon.MaxDiscountAmount,
        coupon.MinOrderAmount,
        coupon.StartsAt,
        coupon.EndsAt,
        usageLimit,
        coupon.IsActive);

    private static CheckoutQuote QuoteFrom(Coupon coupon) =>
        new(coupon, coupon.Code, 1000, 100, 0, 900);

    private static DbContextOptions<AppDbContext> TestOptions(CouponTestDatabaseGuard guard) =>
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(guard.ConnectionString.ConnectionString, sql => sql.CommandTimeout(45))
            .Options;

    private static DbContextOptions<AppDbContext> TestOptions(
        CouponTestDatabaseGuard guard,
        DbCommandInterceptor interceptor) =>
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(guard.ConnectionString.ConnectionString, sql => sql.CommandTimeout(45))
            .AddInterceptors(interceptor)
            .Options;

    private static async Task WaitForSqlLockWaitAsync(
        CouponTestDatabaseGuard guard,
        int waitingSessionId,
        int expectedBlockingSessionId)
    {
        await using var monitor = new SqlConnection(guard.ConnectionString.ConnectionString);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        try
        {
            await monitor.OpenAsync(timeout.Token);
            while (true)
            {
                await using var command = monitor.CreateCommand();
                command.CommandTimeout = 5;
                command.CommandText = """
                    SELECT CAST(blocking_session_id AS int), wait_type
                    FROM sys.dm_exec_requests
                    WHERE session_id = @sessionId;
                    """;
                command.Parameters.AddWithValue("@sessionId", waitingSessionId);

                await using var reader = await command.ExecuteReaderAsync(timeout.Token);
                if (await reader.ReadAsync(timeout.Token))
                {
                    var blockingSessionId = reader.GetInt32(0);
                    var waitType = reader.IsDBNull(1) ? null : reader.GetString(1);
                    if (blockingSessionId == expectedBlockingSessionId
                        && waitType?.StartsWith("LCK_M_", StringComparison.Ordinal) == true)
                    {
                        return;
                    }
                }

                await reader.DisposeAsync();
                await Task.Delay(TimeSpan.FromMilliseconds(25), timeout.Token);
            }
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            var finalStates = await ReadSqlSessionStatesAsync(
                guard, waitingSessionId, expectedBlockingSessionId);
            throw new TimeoutException(
                $"SQL Server did not report session {waitingSessionId} waiting on a lock held by session " +
                $"{expectedBlockingSessionId} within 30 seconds. Final session states: {finalStates}",
                exception);
        }
    }

    private static async Task<string> ReadSqlSessionStatesAsync(
        CouponTestDatabaseGuard guard,
        int waitingSessionId,
        int expectedBlockingSessionId)
    {
        try
        {
            await using var diagnostic = new SqlConnection(guard.ConnectionString.ConnectionString);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await diagnostic.OpenAsync(timeout.Token);
            await using var command = diagnostic.CreateCommand();
            command.CommandTimeout = 5;
            command.CommandText = """
                SELECT
                    CAST(session_id AS int),
                    CAST(blocking_session_id AS int),
                    wait_type,
                    status
                FROM sys.dm_exec_requests
                WHERE session_id IN (@waitingSessionId, @blockingSessionId)
                ORDER BY session_id;
                """;
            command.Parameters.AddWithValue("@waitingSessionId", waitingSessionId);
            command.Parameters.AddWithValue("@blockingSessionId", expectedBlockingSessionId);

            var states = new Dictionary<int, string>();
            await using var reader = await command.ExecuteReaderAsync(timeout.Token);
            while (await reader.ReadAsync(timeout.Token))
            {
                var sessionId = reader.GetInt32(0);
                var blockingSessionId = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
                var waitType = reader.IsDBNull(2) ? "<null>" : reader.GetString(2);
                var status = reader.IsDBNull(3) ? "<null>" : reader.GetString(3);
                states[sessionId] =
                    $"session_id={sessionId}, blocking_session_id={blockingSessionId}, " +
                    $"wait_type={waitType}, status={status}";
            }

            return string.Join("; ", new[] { waitingSessionId, expectedBlockingSessionId }.Select(sessionId =>
                states.TryGetValue(sessionId, out var state)
                    ? state
                    : $"session_id={sessionId}, blocking_session_id=<no active request>, " +
                      "wait_type=<no active request>, status=<no active request>"));
        }
        catch (Exception exception)
        {
            return $"DMV diagnostic query failed ({exception.GetType().Name}): {exception.Message}. " +
                   $"Affected session_id values: {waitingSessionId}, {expectedBlockingSessionId}.";
        }
    }

    private static async Task<TestDatabaseScope> OpenTestDatabaseAsync()
    {
        var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        var db = new AppDbContext(TestOptions(guard));
        try
        {
            var transaction = await db.Database.BeginTransactionAsync();
            return new TestDatabaseScope(db, transaction);
        }
        catch
        {
            await db.DisposeAsync();
            throw;
        }
    }

    private sealed class TestDatabaseScope(AppDbContext db, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction) : IAsyncDisposable
    {
        public AppDbContext Db { get; } = db;

        public async ValueTask DisposeAsync()
        {
            await transaction.RollbackAsync();
            await transaction.DisposeAsync();
            await Db.DisposeAsync();
        }
    }

    private sealed class CouponUsageLimitUpdateInterceptor : DbCommandInterceptor
    {
        private readonly TaskCompletionSource<UpdateExecutionPoint> usageLimitUpdate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource releaseUpdate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ConcurrentQueue<string> observedCommands = new();
        private int captured;

        public async Task<UpdateExecutionPoint> WaitForUsageLimitUpdateAsync()
        {
            try
            {
                return await usageLimitUpdate.Task.WaitAsync(TimeSpan.FromSeconds(30));
            }
            catch (TimeoutException exception)
            {
                throw new TimeoutException(
                    "No matching coupon usage-limit UPDATE was intercepted. Observed commands: " +
                    string.Join(Environment.NewLine, observedCommands), exception);
            }
        }

        public void ReleaseUpdate() => releaseUpdate.TrySetResult();

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (CaptureUpdate(command, nameof(NonQueryExecutingAsync)))
            {
                await releaseUpdate.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }
            return result;
        }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (CaptureUpdate(command, nameof(ReaderExecutingAsync)))
            {
                await releaseUpdate.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }
            return result;
        }

        public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<object> result,
            CancellationToken cancellationToken = default)
        {
            if (CaptureUpdate(command, nameof(ScalarExecutingAsync)))
            {
                await releaseUpdate.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }
            return result;
        }

        private bool CaptureUpdate(DbCommand command, string callback)
        {
            if (!command.CommandText.Contains("UPDATE", StringComparison.OrdinalIgnoreCase)
                || !command.CommandText.Contains("UsedCount", StringComparison.OrdinalIgnoreCase))
            {
                observedCommands.Enqueue($"{callback}: {command.CommandText}");
                return false;
            }

            if (Interlocked.CompareExchange(ref captured, 1, 0) != 0) return false;
            observedCommands.Enqueue($"{callback}: {command.CommandText}");
            var connection = Assert.IsType<SqlConnection>(command.Connection);
            usageLimitUpdate.TrySetResult(new UpdateExecutionPoint(callback, connection.ServerProcessId));
            return true;
        }
    }

    private sealed record UpdateExecutionPoint(string Callback, int SessionId);
}
