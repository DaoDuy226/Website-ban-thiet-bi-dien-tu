using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Payments;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Services.Orders;

public sealed class VnPayOrderExpiryWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<VnPayOrderExpiryWorker> logger) : BackgroundService
{
    private const int BatchSize = 100;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepOnceAsync(DateTime.UtcNow, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "VNPay order expiry sweep failed.");
            }

            try
            {
                await Task.Delay(PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    public async Task SweepOnceAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var deadlineCutoff = nowUtc - PaymentResponsePolicy.VnPayOrderWindow;
        DateTime? cursorFirstAttemptCreatedAt = null;
        var cursorOrderId = 0;

        while (true)
        {
            ExpiredOrderCandidate[] candidates;
            await using (var discoveryScope = scopeFactory.CreateAsyncScope())
            {
                var db = discoveryScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var firstAttemptPerOrder = db.Payments.AsNoTracking()
                    .GroupBy(payment => payment.OrderId)
                    .Select(group => new
                    {
                        OrderId = group.Key,
                        FirstAttemptCreatedAt = group.Min(payment => payment.CreatedAt)
                    })
                    .Where(attempt => attempt.FirstAttemptCreatedAt <= deadlineCutoff);

                var query = from order in db.Orders.AsNoTracking()
                            join attempt in firstAttemptPerOrder on order.Id equals attempt.OrderId
                            where order.PaymentMethod == PaymentMethod.VnPay
                                && order.OrderStatus == OrderStatus.PendingPayment
                                && order.PaymentStatus == PaymentStatus.Unpaid
                            select new
                            {
                                OrderId = order.Id,
                                attempt.FirstAttemptCreatedAt
                            };

                if (cursorFirstAttemptCreatedAt is DateTime firstAttemptCreatedAt)
                {
                    query = query.Where(candidate => candidate.FirstAttemptCreatedAt > firstAttemptCreatedAt
                        || (candidate.FirstAttemptCreatedAt == firstAttemptCreatedAt
                            && candidate.OrderId > cursorOrderId));
                }

                candidates = await query
                    .OrderBy(candidate => candidate.FirstAttemptCreatedAt)
                    .ThenBy(candidate => candidate.OrderId)
                    .Take(BatchSize)
                    .Select(candidate => new ExpiredOrderCandidate(
                        candidate.OrderId, candidate.FirstAttemptCreatedAt))
                    .ToArrayAsync(cancellationToken);
            }

            if (candidates.Length == 0)
                return;

            foreach (var candidate in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await using var orderScope = scopeFactory.CreateAsyncScope();
                    var lifecycle = orderScope.ServiceProvider.GetRequiredService<OrderLifecycleService>();
                    if (await lifecycle.ExpireVnPayOrderIfDueAsync(candidate.OrderId, nowUtc, cancellationToken))
                        logger.LogInformation("Cancelled expired unpaid VNPay order {OrderId} and released its resources.", candidate.OrderId);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Expiry cancellation failed for VNPay order {OrderId}; the worker will continue.", candidate.OrderId);
                }
            }

            var lastCandidate = candidates[^1];
            cursorFirstAttemptCreatedAt = lastCandidate.FirstAttemptCreatedAt;
            cursorOrderId = lastCandidate.OrderId;
        }
    }

    private sealed record ExpiredOrderCandidate(int OrderId, DateTime FirstAttemptCreatedAt);
}