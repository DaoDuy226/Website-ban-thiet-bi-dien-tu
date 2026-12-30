using System.Net;
using System.Security.Cryptography;
using System.Text;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Orders;
using ElectronicsStore.Api.Services.Payments;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed partial class OrderLifecycleSqlIntegrationTests
{
    [OrderLifecycleSqlFact]
    public async Task InvalidTmnCodeIsRejectedByIpnAndReturnBeforePaymentOrOrderChanges()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 1, soldCount: 0, withCoupon: false,
            retryAge: TimeSpan.FromMinutes(1));
        try
        {
            await using var db = CreateContext(guard);
            var payment = await db.Payments.Where(item => item.OrderId == fixture.OrderId
                    && item.Status == PaymentAttemptStatus.Pending)
                .Select(item => new { item.Id, item.TxnRef, item.Amount, item.Status }).SingleAsync();
            Assert.Equal(PaymentAttemptStatus.Pending, payment.Status);

            Assert.Equal("97", ReadIpnCode(await SendSuccessIpnAsync(db, payment.TxnRef, payment.Amount, tmnCode: null)));
            Assert.Equal("97", ReadIpnCode(await SendSuccessIpnAsync(db, payment.TxnRef, payment.Amount, tmnCode: "87654321")));
            AssertProblemCode(await SendReturnAsync(db, payment.TxnRef, payment.Amount, tmnCode: null), "INVALID_SIGNATURE");
            AssertProblemCode(await SendReturnAsync(db, payment.TxnRef, payment.Amount, tmnCode: "87654321"), "INVALID_SIGNATURE");

            await using var verifyDb = CreateContext(guard);
            var storedPayment = await verifyDb.Payments.AsNoTracking().SingleAsync(item => item.Id == payment.Id);
            var storedOrder = await verifyDb.Orders.AsNoTracking().SingleAsync(item => item.Id == fixture.OrderId);
            Assert.Equal(PaymentAttemptStatus.Pending, storedPayment.Status);
            Assert.Null(storedPayment.ResponseCode);
            Assert.Null(storedPayment.ProviderTransactionNo);
            Assert.Null(storedPayment.PaidAt);
            Assert.Equal(PaymentStatus.Unpaid, storedOrder.PaymentStatus);
            Assert.Null(storedOrder.PaidAt);
            Assert.Empty(await verifyDb.CancelledOrderPaymentReconciliations
                .Where(item => item.OrderId == fixture.OrderId).ToListAsync());
            Assert.Empty(await verifyDb.PaymentReconciliationCases
                .Where(item => item.OrderId == fixture.OrderId).ToListAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task LateVnPaySuccessForExpiredCancelledOrderIsRecordedWithoutReleasingResourcesAgain()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 2, soldCount: 2, withCoupon: true,
            firstAttemptAge: TimeSpan.FromMinutes(20));
        try
        {
            await using var db = CreateContext(guard);
            Assert.True(await new OrderLifecycleService(db).ExpireVnPayOrderIfDueAsync(
                fixture.OrderId, DateTime.UtcNow, CancellationToken.None));
            var payment = await db.Payments.Where(item => item.OrderId == fixture.OrderId)
                .Select(item => new { item.Id, item.TxnRef, item.Amount }).SingleAsync();

            Assert.Equal("00", ReadIpnCode(await SendSuccessIpnAsync(db, payment.TxnRef, payment.Amount)));
            Assert.Equal(OrderStatus.Cancelled, await db.Orders.Where(item => item.Id == fixture.OrderId)
                .Select(item => item.OrderStatus).SingleAsync());
            Assert.Equal(PaymentStatus.Paid, await db.Orders.Where(item => item.Id == fixture.OrderId)
                .Select(item => item.PaymentStatus).SingleAsync());
            Assert.Equal(PaymentAttemptStatus.Succeeded, await db.Payments.Where(item => item.Id == payment.Id)
                .Select(item => item.Status).SingleAsync());
            Assert.Equal(1, await db.CancelledOrderPaymentReconciliations
                .CountAsync(item => item.OrderId == fixture.OrderId && item.PaymentId == payment.Id));
            Assert.Equal(7, await db.ProductVariants.Where(item => item.Id == fixture.VariantId)
                .Select(item => item.StockQuantity).SingleAsync());
            Assert.Equal(0, await db.FlashSaleItems.Where(item => item.Id == fixture.FlashSaleItemId)
                .Select(item => item.SoldCount).SingleAsync());
            Assert.Equal(0, await db.Coupons.Where(item => item.Id == fixture.CouponId)
                .Select(item => item.UsedCount).SingleAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task RepeatedLateVnPaySuccessCallbackDoesNotCreateAnotherReconciliation()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 2, soldCount: 2, withCoupon: true,
            firstAttemptAge: TimeSpan.FromMinutes(20));
        try
        {
            await using var db = CreateContext(guard);
            Assert.True(await new OrderLifecycleService(db).ExpireVnPayOrderIfDueAsync(
                fixture.OrderId, DateTime.UtcNow, CancellationToken.None));
            var payment = await db.Payments.Where(item => item.OrderId == fixture.OrderId)
                .Select(item => new { item.TxnRef, item.Amount }).SingleAsync();

            Assert.Equal("00", ReadIpnCode(await SendSuccessIpnAsync(db, payment.TxnRef, payment.Amount)));
            Assert.Equal("02", ReadIpnCode(await SendSuccessIpnAsync(db, payment.TxnRef, payment.Amount)));
            Assert.Equal(1, await db.CancelledOrderPaymentReconciliations
                .CountAsync(item => item.OrderId == fixture.OrderId));
            Assert.Equal(OrderStatus.Cancelled, await db.Orders.Where(item => item.Id == fixture.OrderId)
                .Select(item => item.OrderStatus).SingleAsync());
            Assert.Equal(7, await db.ProductVariants.Where(item => item.Id == fixture.VariantId)
                .Select(item => item.StockQuantity).SingleAsync());
            Assert.Equal(0, await db.FlashSaleItems.Where(item => item.Id == fixture.FlashSaleItemId)
                .Select(item => item.SoldCount).SingleAsync());
            Assert.Equal(0, await db.Coupons.Where(item => item.Id == fixture.CouponId)
                .Select(item => item.UsedCount).SingleAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task SuccessfulVnPayCallbackForActiveOrderDoesNotCreateCancelledOrderReconciliation()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 2, soldCount: 2, withCoupon: true);
        try
        {
            await using var db = CreateContext(guard);
            var payment = await db.Payments.Where(item => item.OrderId == fixture.OrderId)
                .Select(item => new { item.TxnRef, item.Amount }).SingleAsync();

            Assert.Equal("00", ReadIpnCode(await SendSuccessIpnAsync(db, payment.TxnRef, payment.Amount)));
            Assert.Equal(OrderStatus.PendingConfirmation, await db.Orders.Where(item => item.Id == fixture.OrderId)
                .Select(item => item.OrderStatus).SingleAsync());
            Assert.Equal(PaymentStatus.Paid, await db.Orders.Where(item => item.Id == fixture.OrderId)
                .Select(item => item.PaymentStatus).SingleAsync());
            Assert.Empty(await db.CancelledOrderPaymentReconciliations
                .Where(item => item.OrderId == fixture.OrderId).ToListAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task SuccessfulVnPayReplayWithDifferentTransactionNoKeepsOriginalAndLogsWarning()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 1, soldCount: 0, withCoupon: false);
        try
        {
            await using var db = CreateContext(guard);
            var payment = await db.Payments.Where(item => item.OrderId == fixture.OrderId)
                .Select(item => new { item.Id, item.TxnRef, item.Amount }).SingleAsync();
            var logger = new CapturingLogger<VnPayCallbackController>();

            Assert.Equal("00", ReadIpnCode(await SendSuccessIpnAsync(
                db, payment.TxnRef, payment.Amount, logger: logger)));
            Assert.Equal("02", ReadIpnCode(await SendSuccessIpnAsync(
                db, payment.TxnRef, payment.Amount, transactionNo: "9900654321", logger: logger)));

            await using var verifyDb = CreateContext(guard);
            var storedPayment = await verifyDb.Payments.AsNoTracking().SingleAsync(item => item.Id == payment.Id);
            Assert.Equal("9900123456", storedPayment.ProviderTransactionNo);
            Assert.Empty(await verifyDb.PaymentReconciliationCases
                .Where(item => item.OrderId == fixture.OrderId).ToListAsync());
            Assert.Empty(await verifyDb.CancelledOrderPaymentReconciliations
                .Where(item => item.OrderId == fixture.OrderId).ToListAsync());

            var warning = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
            Assert.Contains($"OrderId {fixture.OrderId}", warning.Message, StringComparison.Ordinal);
            Assert.Contains($"PaymentId {payment.Id}", warning.Message, StringComparison.Ordinal);
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task DuplicateVnPaySuccessOnUncancelledOrderStillUsesExistingReconciliationCase()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 2, soldCount: 2, withCoupon: true,
            firstAttemptAge: TimeSpan.FromMinutes(20), retryAge: TimeSpan.FromMinutes(1));
        try
        {
            await using var db = CreateContext(guard);
            var payments = await db.Payments.Where(item => item.OrderId == fixture.OrderId)
                .OrderBy(item => item.CreatedAt)
                .Select(item => new { item.Id, item.TxnRef, item.Amount }).ToListAsync();

            Assert.Equal(2, payments.Count);
            Assert.Equal("00", ReadIpnCode(await SendSuccessIpnAsync(db, payments[0].TxnRef, payments[0].Amount)));
            Assert.Equal("00", ReadIpnCode(await SendSuccessIpnAsync(db, payments[1].TxnRef, payments[1].Amount)));
            Assert.Equal(1, await db.PaymentReconciliationCases
                .CountAsync(item => item.OrderId == fixture.OrderId
                    && item.DuplicatePaymentId == payments[1].Id));
            Assert.Empty(await db.CancelledOrderPaymentReconciliations
                .Where(item => item.OrderId == fixture.OrderId).ToListAsync());
            Assert.Equal(OrderStatus.PendingConfirmation, await db.Orders.Where(item => item.Id == fixture.OrderId)
                .Select(item => item.OrderStatus).SingleAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task CancelledOrderPaymentReconciliationCompositeForeignKeyRejectsPaymentFromAnotherOrder()
    {
        var guard = await VerifiedGuardAsync();
        Fixture? firstFixture = null;
        Fixture? secondFixture = null;
        Exception? testException = null;
        try
        {
            var first = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 1, soldCount: 1, withCoupon: false);
            firstFixture = first;
            var second = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 1, soldCount: 1, withCoupon: false);
            secondFixture = second;

            await using var db = CreateContext(guard);
            var otherPaymentId = await db.Payments.Where(item => item.OrderId == second.OrderId)
                .Select(item => item.Id).SingleAsync();
            db.CancelledOrderPaymentReconciliations.Add(new CancelledOrderPaymentReconciliation
            {
                OrderId = first.OrderId,
                PaymentId = otherPaymentId,
                Status = PaymentReconciliationStatus.PendingReview
            });

            await Assert.ThrowsAsync<Microsoft.EntityFrameworkCore.DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Empty(await db.CancelledOrderPaymentReconciliations
                .Where(item => item.OrderId == first.OrderId).ToListAsync());
        }
        catch (Exception exception)
        {
            testException = exception;
            throw;
        }
        finally
        {
            var cleanupErrors = new List<Exception>();
            if (secondFixture is not null)
            {
                try
                {
                    await CleanupAsync(guard, secondFixture);
                }
                catch (Exception exception)
                {
                    cleanupErrors.Add(exception);
                }
            }
            if (firstFixture is not null)
            {
                try
                {
                    await CleanupAsync(guard, firstFixture);
                }
                catch (Exception exception)
                {
                    cleanupErrors.Add(exception);
                }
            }

            if (cleanupErrors.Count > 0)
            {
                if (testException is not null)
                    cleanupErrors.Insert(0, testException);
                throw new AggregateException("Composite-FK test operation and fixture cleanup failed.", cleanupErrors);
            }
        }
    }
    [OrderLifecycleSqlFact]
    public async Task LateSecondVnPaySuccessOnCancelledOrderKeepsBothReconciliationRecords()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 2, soldCount: 2, withCoupon: true,
            firstAttemptAge: TimeSpan.FromMinutes(20), retryAge: TimeSpan.FromMinutes(1));
        try
        {
            await using var db = CreateContext(guard);
            Assert.True(await new OrderLifecycleService(db).ExpireVnPayOrderIfDueAsync(
                fixture.OrderId, DateTime.UtcNow, CancellationToken.None));
            var payments = await db.Payments.Where(item => item.OrderId == fixture.OrderId)
                .OrderBy(item => item.CreatedAt)
                .Select(item => new { item.Id, item.TxnRef, item.Amount }).ToListAsync();
            Assert.Equal(2, payments.Count);

            await db.Payments.Where(item => item.Id == payments[0].Id)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.Status, PaymentAttemptStatus.Succeeded)
                    .SetProperty(item => item.IsPrimary, true)
                    .SetProperty(item => item.PaidAt, DateTime.UtcNow));
            await db.Orders.Where(item => item.Id == fixture.OrderId)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.PaymentStatus, PaymentStatus.Paid)
                    .SetProperty(item => item.PaidAt, DateTime.UtcNow));

            Assert.Equal("00", ReadIpnCode(await SendSuccessIpnAsync(db, payments[1].TxnRef, payments[1].Amount)));
            Assert.Equal(OrderStatus.Cancelled, await db.Orders.Where(item => item.Id == fixture.OrderId)
                .Select(item => item.OrderStatus).SingleAsync());
            Assert.Equal(1, await db.CancelledOrderPaymentReconciliations
                .CountAsync(item => item.OrderId == fixture.OrderId && item.PaymentId == payments[1].Id));
            Assert.Equal(1, await db.PaymentReconciliationCases
                .CountAsync(item => item.OrderId == fixture.OrderId
                    && item.DuplicatePaymentId == payments[1].Id
                    && item.PrimaryPaymentId == payments[0].Id));
            Assert.Equal(1, await db.Payments.CountAsync(item => item.OrderId == fixture.OrderId
                && item.Status == PaymentAttemptStatus.Succeeded && item.IsPrimary));
            Assert.Equal(7, await db.ProductVariants.Where(item => item.Id == fixture.VariantId)
                .Select(item => item.StockQuantity).SingleAsync());
            Assert.Equal(0, await db.FlashSaleItems.Where(item => item.Id == fixture.FlashSaleItemId)
                .Select(item => item.SoldCount).SingleAsync());
            Assert.Equal(0, await db.Coupons.Where(item => item.Id == fixture.CouponId)
                .Select(item => item.UsedCount).SingleAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task ConcurrentCallbacksForSameCancelledPaymentCreateOnlyOneReconciliation()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 2, soldCount: 2, withCoupon: true,
            firstAttemptAge: TimeSpan.FromMinutes(20));
        try
        {
            await using (var expireDb = CreateContext(guard))
            {
                Assert.True(await new OrderLifecycleService(expireDb).ExpireVnPayOrderIfDueAsync(
                    fixture.OrderId, DateTime.UtcNow, CancellationToken.None));
            }
            await using var firstDb = CreateContext(guard);
            await using var secondDb = CreateContext(guard);
            var payment = await firstDb.Payments.Where(item => item.OrderId == fixture.OrderId)
                .Select(item => new { item.TxnRef, item.Amount }).SingleAsync();

            var (firstResult, secondResult) = await RunConcurrentlyAsync(
                () => SendSuccessIpnAsync(firstDb, payment.TxnRef, payment.Amount),
                () => SendSuccessIpnAsync(secondDb, payment.TxnRef, payment.Amount));
            var codes = new[] { firstResult, secondResult };

            Assert.All(codes, result => Assert.Contains(ReadIpnCode(result), new[] { "00", "02" }));
            await using var verifyDb = CreateContext(guard);
            Assert.Equal(1, await verifyDb.CancelledOrderPaymentReconciliations
                .CountAsync(item => item.OrderId == fixture.OrderId));
            Assert.Equal(OrderStatus.Cancelled, await verifyDb.Orders.Where(item => item.Id == fixture.OrderId)
                .Select(item => item.OrderStatus).SingleAsync());
            Assert.Equal(7, await verifyDb.ProductVariants.Where(item => item.Id == fixture.VariantId)
                .Select(item => item.StockQuantity).SingleAsync());
            Assert.Equal(0, await verifyDb.FlashSaleItems.Where(item => item.Id == fixture.FlashSaleItemId)
                .Select(item => item.SoldCount).SingleAsync());
            Assert.Equal(0, await verifyDb.Coupons.Where(item => item.Id == fixture.CouponId)
                .Select(item => item.UsedCount).SingleAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task ConcurrentCallbacksForDifferentPaymentsCreateOnlyOnePrimaryPayment()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 2, soldCount: 2, withCoupon: true,
            firstAttemptAge: TimeSpan.FromMinutes(20), retryAge: TimeSpan.FromMinutes(1));
        try
        {
            await using var firstDb = CreateContext(guard);
            await using var secondDb = CreateContext(guard);
            var payments = await firstDb.Payments.Where(item => item.OrderId == fixture.OrderId)
                .OrderBy(item => item.CreatedAt)
                .Select(item => new { item.Id, item.TxnRef, item.Amount }).ToListAsync();
            Assert.Equal(2, payments.Count);

            var (firstResult, secondResult) = await RunConcurrentlyAsync(
                () => SendSuccessIpnAsync(firstDb, payments[0].TxnRef, payments[0].Amount),
                () => SendSuccessIpnAsync(secondDb, payments[1].TxnRef, payments[1].Amount));
            var results = new[] { firstResult, secondResult };

            Assert.All(results, result => Assert.Contains(ReadIpnCode(result), new[] { "00", "02" }));
            await using var verifyDb = CreateContext(guard);
            Assert.Equal(1, await verifyDb.Payments.CountAsync(item => item.OrderId == fixture.OrderId
                && item.Status == PaymentAttemptStatus.Succeeded && item.IsPrimary));
            Assert.Equal(2, await verifyDb.Payments.CountAsync(item => item.OrderId == fixture.OrderId
                && item.Status == PaymentAttemptStatus.Succeeded));
            Assert.Equal(1, await verifyDb.PaymentReconciliationCases
                .CountAsync(item => item.OrderId == fixture.OrderId));
            Assert.Empty(await verifyDb.CancelledOrderPaymentReconciliations
                .Where(item => item.OrderId == fixture.OrderId).ToListAsync());
            Assert.Equal(OrderStatus.PendingConfirmation, await verifyDb.Orders.Where(item => item.Id == fixture.OrderId)
                .Select(item => item.OrderStatus).SingleAsync());
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task ExpiryWorkerRacingSuccessfulCallbackReleasesResourcesAtMostOnce()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, PaymentMethod.VnPay, quantity: 2, soldCount: 2, withCoupon: true,
            firstAttemptAge: TimeSpan.FromMinutes(20));
        try
        {
            var now = DateTime.UtcNow;
            await using var callbackDb = CreateContext(guard);
            var payment = await callbackDb.Payments.Where(item => item.OrderId == fixture.OrderId)
                .Select(item => new { item.TxnRef, item.Amount }).SingleAsync();

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDbContext<AppDbContext>(options => options.UseSqlServer(
                guard.ConnectionString.ConnectionString));
            services.AddScoped<OrderLifecycleService>();
            await using var provider = services.BuildServiceProvider();
            var worker = new VnPayOrderExpiryWorker(
                provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<VnPayOrderExpiryWorker>.Instance);

            var (expiryCompleted, callbackResult) = await RunConcurrentlyAsync(
                async () =>
                {
                    await worker.SweepOnceAsync(now, CancellationToken.None);
                    return true;
                },
                () => SendSuccessIpnAsync(callbackDb, payment.TxnRef, payment.Amount));
            Assert.True(expiryCompleted);

            Assert.Contains(ReadIpnCode(callbackResult), new[] { "00", "02" });
            await using var verifyDb = CreateContext(guard);
            Assert.Equal(PaymentAttemptStatus.Succeeded, await verifyDb.Payments
                .Where(item => item.OrderId == fixture.OrderId).Select(item => item.Status).SingleAsync());
            var orderStatus = await verifyDb.Orders.Where(item => item.Id == fixture.OrderId)
                .Select(item => item.OrderStatus).SingleAsync();
            var stock = await verifyDb.ProductVariants.Where(item => item.Id == fixture.VariantId)
                .Select(item => item.StockQuantity).SingleAsync();
            var soldCount = await verifyDb.FlashSaleItems.Where(item => item.Id == fixture.FlashSaleItemId)
                .Select(item => item.SoldCount).SingleAsync();
            var usedCount = await verifyDb.Coupons.Where(item => item.Id == fixture.CouponId)
                .Select(item => item.UsedCount).SingleAsync();

            if (orderStatus == OrderStatus.Cancelled)
            {
                Assert.Equal(7, stock);
                Assert.Equal(0, soldCount);
                Assert.Equal(0, usedCount);
                Assert.Equal(1, await verifyDb.CancelledOrderPaymentReconciliations
                    .CountAsync(item => item.OrderId == fixture.OrderId));
            }
            else
            {
                Assert.Equal(OrderStatus.PendingConfirmation, orderStatus);
                Assert.Equal(5, stock);
                Assert.Equal(2, soldCount);
                Assert.Equal(1, usedCount);
                Assert.Empty(await verifyDb.CancelledOrderPaymentReconciliations
                    .Where(item => item.OrderId == fixture.OrderId).ToListAsync());
            }
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    private static async Task<(TFirst First, TSecond Second)> RunConcurrentlyAsync<TFirst, TSecond>(
        Func<Task<TFirst>> first, Func<Task<TSecond>> second)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var readyCount = 0;
        var barrierTimeout = TimeSpan.FromSeconds(10);

        async Task<T> WaitForStartAsync<T>(Func<Task<T>> operation)
        {
            if (Interlocked.Increment(ref readyCount) == 2)
                ready.TrySetResult();

            await start.Task.WaitAsync(barrierTimeout);
            return await operation();
        }

        var firstTask = WaitForStartAsync(first);
        var secondTask = WaitForStartAsync(second);
        try
        {
            await ready.Task.WaitAsync(barrierTimeout);
        }
        catch (TimeoutException exception)
        {
            start.TrySetException(exception);
            try
            {
                await Task.WhenAll((Task)firstTask, secondTask);
            }
            catch (TimeoutException)
            {
                // Observe both barrier failures before preserving the timeout that triggered them.
            }
            throw;
        }

        start.TrySetResult();
        await Task.WhenAll((Task)firstTask, secondTask);
        return (await firstTask, await secondTask);
    }

    private static Task<IActionResult> SendSuccessIpnAsync(
        AppDbContext db,
        string txnRef,
        long amount,
        string? tmnCode = "12345678",
        string transactionNo = "9900123456",
        ILogger<VnPayCallbackController>? logger = null) =>
        SendCallbackAsync(db, txnRef, amount, isReturn: false, tmnCode, transactionNo, logger);

    private static Task<IActionResult> SendReturnAsync(
        AppDbContext db,
        string txnRef,
        long amount,
        string? tmnCode = "12345678",
        string transactionNo = "9900123456",
        ILogger<VnPayCallbackController>? logger = null) =>
        SendCallbackAsync(db, txnRef, amount, isReturn: true, tmnCode, transactionNo, logger);

    private static async Task<IActionResult> SendCallbackAsync(
        AppDbContext db,
        string txnRef,
        long amount,
        bool isReturn,
        string? tmnCode,
        string transactionNo = "9900123456",
        ILogger<VnPayCallbackController>? logger = null)
    {
        const string secret = "0123456789abcdef0123456789abcdef";
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Amount"] = checked(amount * 100).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["vnp_ResponseCode"] = "00",
            ["vnp_TxnRef"] = txnRef,
            ["vnp_TransactionNo"] = transactionNo,
            ["vnp_TransactionStatus"] = "00"
        };
        if (tmnCode is not null) values["vnp_TmnCode"] = tmnCode;
        var canonical = string.Join("&", values.Select(pair =>
            $"{WebUtility.UrlEncode(pair.Key)}={WebUtility.UrlEncode(pair.Value)}"));
        var signature = Convert.ToHexString(HMACSHA512.HashData(
            Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
        var queryValues = values.ToDictionary(
            pair => pair.Key, pair => new StringValues(pair.Value), StringComparer.Ordinal);
        queryValues["vnp_SecureHash"] = new StringValues(signature);

        var environment = new CallbackTestHostEnvironment();
        var options = new VnPayOptions
        {
            ReturnUrl = "https://example.test/payment/return",
            Sandbox = new VnPayEnvironmentOptions
            {
                GatewayUrl = "https://sandbox.vnpayment.vn/payment",
                TmnCode = "12345678",
                HashSecret = secret
            }
        };
        var controller = new VnPayCallbackController(
            db,
            new VnPayService(Microsoft.Extensions.Options.Options.Create(options), environment, new VnPayOptionsValidator(environment)),
            logger ?? NullLogger<VnPayCallbackController>.Instance);
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Query = new QueryCollection(queryValues);
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        return isReturn
            ? await controller.Return(CancellationToken.None)
            : await controller.Ipn(CancellationToken.None);
    }

    private static void AssertProblemCode(IActionResult result, string expectedCode)
    {
        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, response.StatusCode);
        Assert.Equal(expectedCode, Assert.IsAssignableFrom<ProblemDetails>(response.Value).Extensions["code"]);
    }

    private static string? ReadIpnCode(IActionResult result)
    {
        var json = Assert.IsType<JsonResult>(result);
        return json.Value?.GetType().GetProperty("RspCode")?.GetValue(json.Value) as string;
    }

    private sealed class CallbackTestHostEnvironment : IHostEnvironment
    {
        public string ApplicationName { get; set; } = "ElectronicsStore.Api.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public string EnvironmentName { get; set; } = Environments.Development;
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
