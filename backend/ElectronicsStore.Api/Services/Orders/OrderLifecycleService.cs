using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Marketing;
using ElectronicsStore.Api.Services.Payments;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Services.Orders;

public enum OrderCancellationResult
{
    Cancelled,
    AlreadyCancelled,
    NotFound,
    Conflict,
    NotEligible
}

public sealed class OrderResourceReleaseException(string message) : Exception(message);

public sealed class OrderLifecycleService(AppDbContext db)
{
    public async Task<OrderCancellationResult> CancelAdminOrderAsync(
        int orderId, OrderStatus expectedOrderStatus, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var locked = await LockOrderAsync(orderId, cancellationToken);
            if (locked is null)
            {
                await transaction.CommitAsync(cancellationToken);
                return OrderCancellationResult.NotFound;
            }
            if (locked.OrderStatus != expectedOrderStatus)
            {
                await transaction.CommitAsync(cancellationToken);
                return OrderCancellationResult.Conflict;
            }
            if (locked.OrderStatus is not (OrderStatus.PendingConfirmation or OrderStatus.Confirmed)
                || locked.PaymentStatus != PaymentStatus.Unpaid)
            {
                await transaction.CommitAsync(cancellationToken);
                return OrderCancellationResult.NotEligible;
            }

            var order = await LoadOrderAsync(orderId, cancellationToken);
            await ReleaseResourcesAsync(order, expirePendingAttempts: false, cancellationToken);
            var changed = await db.Orders
                .Where(item => item.Id == order.Id
                    && item.OrderStatus == expectedOrderStatus
                    && item.PaymentStatus == PaymentStatus.Unpaid)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.OrderStatus, OrderStatus.Cancelled)
                    .SetProperty(item => item.UpdatedAt, DateTime.UtcNow), cancellationToken);
            if (changed != 1)
                throw new OrderResourceReleaseException("The admin order state changed during cancellation.");

            await transaction.CommitAsync(cancellationToken);
            return OrderCancellationResult.Cancelled;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<OrderCancellationResult> CancelCodOrderAsync(
        int orderId, string userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var locked = await LockOrderAsync(orderId, cancellationToken);
            if (locked is null || locked.UserId != userId)
            {
                await transaction.CommitAsync(cancellationToken);
                return OrderCancellationResult.NotFound;
            }
            if (locked.OrderStatus == OrderStatus.Cancelled)
            {
                await transaction.CommitAsync(cancellationToken);
                return OrderCancellationResult.AlreadyCancelled;
            }
            if (locked.PaymentMethod != PaymentMethod.Cod
                || locked.OrderStatus != OrderStatus.PendingConfirmation
                || locked.PaymentStatus != PaymentStatus.Unpaid)
            {
                await transaction.CommitAsync(cancellationToken);
                return OrderCancellationResult.NotEligible;
            }

            var order = await LoadOrderAsync(orderId, cancellationToken);
            await ReleaseResourcesAsync(order, expirePendingAttempts: false, cancellationToken);
            var changed = await db.Orders
                .Where(item => item.Id == order.Id
                    && item.OrderStatus == OrderStatus.PendingConfirmation
                    && item.PaymentMethod == PaymentMethod.Cod
                    && item.PaymentStatus == PaymentStatus.Unpaid)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.OrderStatus, OrderStatus.Cancelled)
                    .SetProperty(item => item.UpdatedAt, DateTime.UtcNow), cancellationToken);
            if (changed != 1)
                throw new OrderResourceReleaseException("The COD order state changed during cancellation.");

            await transaction.CommitAsync(cancellationToken);
            return OrderCancellationResult.Cancelled;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<bool> ExpireVnPayOrderIfDueAsync(
        int orderId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var locked = await LockOrderAsync(orderId, cancellationToken);
            if (locked is null || locked.PaymentMethod != PaymentMethod.VnPay
                || locked.OrderStatus != OrderStatus.PendingPayment
                || locked.PaymentStatus != PaymentStatus.Unpaid)
            {
                await transaction.CommitAsync(cancellationToken);
                return false;
            }

            var order = await LoadOrderAsync(orderId, cancellationToken);
            if (order.Payments.Any(payment => payment.Status == PaymentAttemptStatus.Succeeded)
                || PaymentResponsePolicy.GetVnPayDeadline(order) is not DateTime deadline
                || PaymentResponsePolicy.NormalizeUtc(nowUtc) < deadline)
            {
                await transaction.CommitAsync(cancellationToken);
                return false;
            }

            await ReleaseResourcesAsync(order, expirePendingAttempts: true, cancellationToken);
            var changed = await db.Orders
                .Where(item => item.Id == order.Id
                    && item.PaymentMethod == PaymentMethod.VnPay
                    && item.OrderStatus == OrderStatus.PendingPayment
                    && item.PaymentStatus == PaymentStatus.Unpaid)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.OrderStatus, OrderStatus.Cancelled)
                    .SetProperty(item => item.UpdatedAt, nowUtc), cancellationToken);
            if (changed != 1)
                throw new OrderResourceReleaseException("The VNPay order state changed during expiry cancellation.");

            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task<Order?> LockOrderAsync(int orderId, CancellationToken cancellationToken) =>
        await db.Orders
            .FromSqlInterpolated($"SELECT * FROM [Orders] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {orderId}")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

    private Task<Order> LoadOrderAsync(int orderId, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking()
            .Include(order => order.Items)
            .Include(order => order.Payments)
            .SingleAsync(order => order.Id == orderId, cancellationToken);

    private async Task ReleaseResourcesAsync(
        Order order, bool expirePendingAttempts, CancellationToken cancellationToken)
    {
        var items = order.Items.OrderBy(item => item.VariantId).ThenBy(item => item.Id).ToArray();
        foreach (var item in items)
        {
            if (item.Quantity <= 0)
                throw new OrderResourceReleaseException($"OrderItem {item.Id} has an invalid quantity.");
            var stockChanged = await db.ProductVariants
                .Where(variant => variant.Id == item.VariantId
                    && variant.StockQuantity <= int.MaxValue - item.Quantity)
                .ExecuteUpdateAsync(update => update.SetProperty(
                    variant => variant.StockQuantity, variant => variant.StockQuantity + item.Quantity), cancellationToken);
            if (stockChanged != 1)
                throw new OrderResourceReleaseException($"Stock could not be restored for OrderItem {item.Id}.");

            if (item.FlashSaleItemId is int flashSaleItemId
                && !await FlashSalePricing.ReleaseAsync(db, flashSaleItemId, item.Quantity, cancellationToken))
                throw new OrderResourceReleaseException($"Flash Sale reservation could not be released for OrderItem {item.Id}.");
        }

        if (order.CouponId is int couponId)
        {
            var couponChanged = await db.Coupons
                .Where(coupon => coupon.Id == couponId && coupon.UsedCount > 0)
                .ExecuteUpdateAsync(update => update.SetProperty(
                    coupon => coupon.UsedCount, coupon => coupon.UsedCount - 1), cancellationToken);
            if (couponChanged != 1)
                throw new OrderResourceReleaseException($"Coupon usage could not be released for Order {order.Id}.");
        }

        if (order.WalletClaimId is int claimId && order.CouponId is int walletCouponId)
        {
            await db.UserClaimedCoupons.Where(claim => claim.Id == claimId
                    && claim.UserId == order.UserId && claim.CouponId == walletCouponId && claim.IsUsed)
                .ExecuteUpdateAsync(update => update.SetProperty(claim => claim.IsUsed, false), cancellationToken);
        }

        if (expirePendingAttempts)
        {
            await db.Payments
                .Where(payment => payment.OrderId == order.Id && payment.Status == PaymentAttemptStatus.Pending)
                .ExecuteUpdateAsync(update => update.SetProperty(
                    payment => payment.Status, PaymentAttemptStatus.Expired), cancellationToken);
        }
    }
}
