using System.Text.Json.Serialization;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Payments;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ElectronicsStore.Api.Controllers;

[ApiController]
[Route("api/payments/vnpay")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class VnPayCallbackController(
    AppDbContext db,
    VnPayService vnPay,
    ILogger<VnPayCallbackController> logger) : ControllerBase
{
    [HttpGet("ipn")]
    public async Task<IActionResult> Ipn(CancellationToken ct)
    {
        if (!VnPayCallbackQueryParser.TryCreate(Request.Query, out var parameters))
            return IpnAck("99", "Invalid request");

        bool signatureIsValid;
        try
        {
            signatureIsValid = vnPay.VerifySignature(parameters);
        }
        catch (Exception ex) when (ex is VnPayConfigurationException or OptionsValidationException)
        {
            logger.LogError("VNPay IPN signature verification is unavailable because configuration is invalid.");
            return IpnAck("99", "Configuration unavailable");
        }

        if (!signatureIsValid)
            return IpnAck("97", "Invalid signature");

        if (!VnPayCallbackRules.TryReadRequiredData(parameters, out var callback)
            || callback is null)
        {
            return IpnAck("99", "Invalid request");
        }

        try
        {
            var payment = await db.Payments.AsNoTracking()
                .Include(item => item.Order)
                .SingleOrDefaultAsync(item => item.TxnRef == callback.TxnRef, ct);
            if (!VnPayCallbackRules.HasMatchingPaymentIdentity(payment, callback.TxnRef))
                return IpnAck("01", "Order not found");

            if (!VnPayCallbackRules.HasMatchingAmount(payment, callback.Amount))
                return IpnAck("04", "Invalid amount");

            return await ApplyIpnAsync(payment!, callback, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "VNPay IPN processing failed for a payment attempt.");
            return IpnAck("99", "Unknown error");
        }
    }

    [HttpGet("return")]
    public async Task<IActionResult> Return(CancellationToken ct)
    {
        Response.Headers["Cache-Control"] = "no-store";

        if (!VnPayCallbackQueryParser.TryCreate(Request.Query, out var parameters))
            return CallbackProblem("INVALID_CALLBACK", "Callback parameters are invalid.");

        bool signatureIsValid;
        try
        {
            signatureIsValid = vnPay.VerifySignature(parameters);
        }
        catch (Exception ex) when (ex is VnPayConfigurationException or OptionsValidationException)
        {
            logger.LogError("VNPay Return signature verification is unavailable because configuration is invalid.");
            return CallbackProblem(
                "VNPAY_NOT_CONFIGURED", "VNPay is not configured.", StatusCodes.Status503ServiceUnavailable);
        }

        if (!signatureIsValid)
            return CallbackProblem("INVALID_SIGNATURE", "Callback signature is invalid.");

        if (!VnPayCallbackRules.TryReadRequiredData(parameters, out var callback)
            || callback is null)
        {
            return CallbackProblem("INVALID_CALLBACK", "Callback parameters are invalid.");
        }

        var payment = await db.Payments.AsNoTracking()
            .Include(item => item.Order)
            .SingleOrDefaultAsync(item => item.TxnRef == callback.TxnRef, ct);
        if (!IsMatchingPayment(payment, callback, out var problem))
            return problem!;

        var order = payment!.Order;
        return Ok(new VnPayReturnResponse(payment.OrderId, order.OrderNumber, PaymentStatusText(order.PaymentStatus)));
    }

    private async Task<IActionResult> ApplyIpnAsync(Payment initialPayment, VnPayCallbackData callback, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // SQL Server keeps this update lock to transaction end. HOLDLOCK also gives this
            // lookup serializable semantics for this key, serializing successful attempts per Order.
            var lockedOrder = await db.Orders
                .FromSqlInterpolated($"SELECT * FROM [Orders] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {initialPayment.OrderId}")
                .AsNoTracking()
                .SingleOrDefaultAsync(ct);
            if (lockedOrder is null
                || lockedOrder.PaymentMethod != PaymentMethod.VnPay
                || lockedOrder.TotalAmount != initialPayment.Amount)
            {
                throw new InvalidOperationException("The matching VNPay order could not be locked or validated.");
            }

            var lockedPayment = await db.Payments.AsNoTracking()
                .Include(payment => payment.Order)
                .SingleOrDefaultAsync(payment => payment.Id == initialPayment.Id, ct);
            if (lockedPayment is null
                || lockedPayment.OrderId != lockedOrder.Id
                || !string.Equals(lockedPayment.TxnRef, callback.TxnRef, StringComparison.Ordinal)
                || !string.Equals(lockedPayment.Provider, "vnpay", StringComparison.OrdinalIgnoreCase)
                || lockedPayment.Amount != initialPayment.Amount
                || lockedPayment.Amount != lockedOrder.TotalAmount
                || !VnPayCallbackRules.HasMatchingAmount(lockedPayment, callback.Amount))
            {
                throw new InvalidOperationException("The matching VNPay payment changed or failed validation during callback processing.");
            }

            // The Order row lock serializes callbacks for all attempts on this Order. Read
            // every attempt after acquiring it so a concurrent callback cannot be missed.
            var attempts = await db.Payments.AsNoTracking()
                .Where(payment => payment.OrderId == initialPayment.OrderId)
                .Select(payment => new { payment.Id, payment.Status, payment.IsPrimary, payment.ProviderTransactionNo })
                .ToListAsync(ct);
            var currentAttempt = attempts.Single(payment => payment.Id == initialPayment.Id);
            var primaryAttempt = attempts.SingleOrDefault(payment =>
                payment.IsPrimary && payment.Status == PaymentAttemptStatus.Succeeded);

            var isSuccess = VnPayCallbackRules.IsSuccess(callback);
            var finalNonSuccess = VnPayCallbackRules.GetCertainNonSuccessStatus(callback);
            var processedAt = DateTime.UtcNow;

            if (isSuccess)
            {
                if (currentAttempt.Status == PaymentAttemptStatus.Succeeded)
                {
                    if (!string.Equals(
                            currentAttempt.ProviderTransactionNo,
                            callback.TransactionNo,
                            StringComparison.Ordinal))
                    {
                        logger.LogWarning(
                            "VNPay successful callback replay has a different transaction number. OrderId {OrderId}; PaymentId {PaymentId}.",
                            initialPayment.OrderId,
                            initialPayment.Id);
                    }

                    await CancelPendingSiblingAttemptsAsync(initialPayment.OrderId, initialPayment.Id, ct);

                    if (lockedOrder.OrderStatus == OrderStatus.Cancelled)
                    {
                        await EnsureCancelledOrderPaymentReconciliationAsync(
                            initialPayment.OrderId, initialPayment.Id, processedAt, ct);
                    }

                    if (currentAttempt.IsPrimary)
                    {
                        await transaction.CommitAsync(ct);
                        return IpnAck("02", "Order already confirmed");
                    }

                    if (primaryAttempt is null)
                        throw new InvalidOperationException("A successful non-primary payment has no primary payment.");

                    var existingCase = await db.PaymentReconciliationCases.AsNoTracking()
                        .AnyAsync(item => item.DuplicatePaymentId == initialPayment.Id, ct);
                    if (!existingCase)
                    {
                        db.PaymentReconciliationCases.Add(new PaymentReconciliationCase
                        {
                            OrderId = initialPayment.OrderId,
                            DuplicatePaymentId = initialPayment.Id,
                            PrimaryPaymentId = primaryAttempt.Id,
                            Status = PaymentReconciliationStatus.PendingReview,
                            CreatedAt = processedAt
                        });
                        await db.SaveChangesAsync(ct);
                    }

                    await transaction.CommitAsync(ct);
                    return IpnAck("02", "Order already confirmed");
                }

                if (currentAttempt.Status is not (PaymentAttemptStatus.Pending
                    or PaymentAttemptStatus.Failed
                    or PaymentAttemptStatus.Expired
                    or PaymentAttemptStatus.Cancelled))
                {
                    await transaction.CommitAsync(ct);
                    return IpnAck("02", "Order already confirmed");
                }

                var isPrimary = primaryAttempt is null;
                var affectedPayment = await db.Payments
                    .Where(payment => payment.Id == initialPayment.Id
                        && payment.OrderId == initialPayment.OrderId
                        && payment.TxnRef == callback.TxnRef
                        && payment.Provider == "vnpay"
                        && payment.Amount == initialPayment.Amount
                        && (payment.Status == PaymentAttemptStatus.Pending
                            || payment.Status == PaymentAttemptStatus.Failed
                            || payment.Status == PaymentAttemptStatus.Expired
                            || payment.Status == PaymentAttemptStatus.Cancelled))
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(payment => payment.Status, PaymentAttemptStatus.Succeeded)
                        .SetProperty(payment => payment.IsPrimary, isPrimary)
                        .SetProperty(payment => payment.ResponseCode, callback.ResponseCode)
                        .SetProperty(payment => payment.ProviderTransactionNo, callback.TransactionNo)
                        .SetProperty(payment => payment.PaidAt, payment => payment.PaidAt ?? processedAt), ct);

                if (affectedPayment == 0)
                {
                    var state = await ReadAttemptStateAsync(initialPayment.Id, ct);
                    if (state?.Status == PaymentAttemptStatus.Succeeded
                        && lockedOrder.OrderStatus == OrderStatus.Cancelled)
                    {
                        await EnsureCancelledOrderPaymentReconciliationAsync(
                            initialPayment.OrderId, initialPayment.Id, processedAt, ct);
                    }
                    await transaction.CommitAsync(ct);
                    return state?.Status == PaymentAttemptStatus.Succeeded
                        ? IpnAck("02", "Order already confirmed")
                        : IpnAck("99", "Unable to update callback state");
                }

                // Keep already-paid state and timestamp. Preserve Cancelled; a successful
                // gateway charge for a cancelled order needs reconciliation, not reopening.
                var affectedOrder = await db.Orders
                    .Where(order => order.Id == initialPayment.OrderId
                        && order.PaymentMethod == PaymentMethod.VnPay
                        && order.TotalAmount == initialPayment.Amount)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(order => order.PaymentStatus, PaymentStatus.Paid)
                        .SetProperty(order => order.PaidAt, order => order.PaidAt ?? processedAt)
                        .SetProperty(order => order.OrderStatus,
                            order => order.OrderStatus == OrderStatus.PendingPayment
                                ? OrderStatus.PendingConfirmation
                                : order.OrderStatus), ct);

                if (affectedOrder != 1)
                    throw new InvalidOperationException("The matching VNPay order could not be updated.");

                await CancelPendingSiblingAttemptsAsync(initialPayment.OrderId, initialPayment.Id, ct);

                if (lockedOrder.OrderStatus == OrderStatus.Cancelled)
                {
                    await EnsureCancelledOrderPaymentReconciliationAsync(
                        initialPayment.OrderId, initialPayment.Id, processedAt, ct);
                }

                if (primaryAttempt is not null)
                {
                    db.PaymentReconciliationCases.Add(new PaymentReconciliationCase
                    {
                        OrderId = initialPayment.OrderId,
                        DuplicatePaymentId = initialPayment.Id,
                        PrimaryPaymentId = primaryAttempt.Id,
                        Status = PaymentReconciliationStatus.PendingReview,
                        CreatedAt = processedAt
                    });
                    await db.SaveChangesAsync(ct);
                }

                var resultingOrderStatus = await db.Orders.AsNoTracking()
                    .Where(order => order.Id == initialPayment.OrderId)
                    .Select(order => order.OrderStatus)
                    .SingleAsync(ct);
                if (resultingOrderStatus == OrderStatus.Cancelled)
                {
                    logger.LogWarning(
                        "VNPay confirmed payment for a cancelled order. The order remains cancelled and requires manual review.");
                }

                await transaction.CommitAsync(ct);
                if (primaryAttempt is not null)
                {
                    logger.LogCritical(
                        "Duplicate VNPay charge detected. OrderId {OrderId}; PrimaryPaymentId {PrimaryPaymentId}; DuplicatePaymentId {DuplicatePaymentId}; ProviderTransactionNo {ProviderTransactionNo}.",
                        initialPayment.OrderId,
                        primaryAttempt.Id,
                        initialPayment.Id,
                        callback.TransactionNo);
                }
                return IpnAck("00", "Confirm Success");
            }

            if (finalNonSuccess is PaymentAttemptStatus.Failed or PaymentAttemptStatus.Expired)
            {
                var affectedPayment = await db.Payments
                    .Where(payment => payment.Id == initialPayment.Id
                        && payment.OrderId == initialPayment.OrderId
                        && payment.TxnRef == callback.TxnRef
                        && payment.Provider == "vnpay"
                        && payment.Status == PaymentAttemptStatus.Pending)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(payment => payment.Status, finalNonSuccess.Value)
                        .SetProperty(payment => payment.ResponseCode, callback.ResponseCode)
                        .SetProperty(payment => payment.ProviderTransactionNo, callback.TransactionNo), ct);

                if (affectedPayment == 1)
                {
                    await transaction.CommitAsync(ct);
                    return IpnAck("00", "Confirm Success");
                }

                var state = await ReadAttemptStateAsync(initialPayment.Id, ct);
                await transaction.CommitAsync(ct);
                if (state?.Status == PaymentAttemptStatus.Succeeded
                    || state?.Status == finalNonSuccess.Value)
                {
                    return IpnAck("02", "Order already confirmed");
                }

                return IpnAck("99", "Unable to update callback state");
            }

            // Incomplete, suspicious (including response code 07), and unconfirmed codes are recorded
            // without changing PaymentStatus, OrderStatus, or attempt status.
            var recorded = await db.Payments
                .Where(payment => payment.Id == initialPayment.Id
                    && payment.OrderId == initialPayment.OrderId
                    && payment.TxnRef == callback.TxnRef
                    && payment.Provider == "vnpay"
                    && (payment.Status == PaymentAttemptStatus.Pending
                        || payment.Status == PaymentAttemptStatus.Failed
                        || payment.Status == PaymentAttemptStatus.Expired))
                .ExecuteUpdateAsync(update => update
                    .SetProperty(payment => payment.ResponseCode, callback.ResponseCode)
                    .SetProperty(payment => payment.ProviderTransactionNo, callback.TransactionNo), ct);

            if (recorded == 0)
            {
                var state = await ReadAttemptStateAsync(initialPayment.Id, ct);
                await transaction.CommitAsync(ct);
                if (state?.Status == PaymentAttemptStatus.Succeeded)
                    return IpnAck("02", "Order already confirmed");
                return IpnAck("99", "Unable to record callback state");
            }

            await transaction.CommitAsync(ct);
            if (recorded == 1 && callback.ResponseCode == "07")
            {
                logger.LogWarning(
                    "VNPay returned suspicious transaction response 07. Payment and order status were not changed.");
            }
            return IpnAck("00", "Callback received; no state transition");
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task EnsureCancelledOrderPaymentReconciliationAsync(
        int orderId, int paymentId, DateTime processedAt, CancellationToken ct)
    {
        var exists = await db.CancelledOrderPaymentReconciliations.AsNoTracking()
            .AnyAsync(item => item.PaymentId == paymentId, ct);
        if (exists)
            return;

        db.CancelledOrderPaymentReconciliations.Add(new CancelledOrderPaymentReconciliation
        {
            OrderId = orderId,
            PaymentId = paymentId,
            Status = PaymentReconciliationStatus.PendingReview,
            CreatedAt = processedAt
        });
        await db.SaveChangesAsync(ct);
    }
    private Task<int> CancelPendingSiblingAttemptsAsync(
        int orderId,
        int successfulPaymentId,
        CancellationToken ct) =>
        db.Payments
            .Where(payment => payment.OrderId == orderId
                && payment.Id != successfulPaymentId
                && payment.Status == PaymentAttemptStatus.Pending)
            .ExecuteUpdateAsync(update => update.SetProperty(
                payment => payment.Status, PaymentAttemptStatus.Cancelled), ct);

    private Task<AttemptState?> ReadAttemptStateAsync(int paymentId, CancellationToken ct) =>
        db.Payments.AsNoTracking()
            .Where(payment => payment.Id == paymentId)
            .Select(payment => new AttemptState(payment.Status))
            .SingleOrDefaultAsync(ct);

    private bool IsMatchingPayment(Payment? payment, VnPayCallbackData callback, out IActionResult? problem)
    {
        if (!VnPayCallbackRules.HasMatchingPaymentIdentity(payment, callback.TxnRef))
        {
            problem = CallbackProblem("PAYMENT_NOT_FOUND", "The matching payment was not found.", StatusCodes.Status404NotFound);
            return false;
        }

        if (VnPayCallbackRules.HasMatchingAmount(payment, callback.Amount))
        {
            problem = null;
            return true;
        }

        problem = CallbackProblem("AMOUNT_MISMATCH", "The callback amount does not match the order.");
        return false;
    }

    private static ObjectResult CallbackProblem(string code, string message, int status = StatusCodes.Status400BadRequest) =>
        ApiProblem.Create(status, code, message);

    private static JsonResult IpnAck(string code, string message) => new(new IpnAcknowledgement(code, message))
    {
        StatusCode = StatusCodes.Status200OK
    };

    private static string OrderStatusText(OrderStatus status) => status switch
    {
        OrderStatus.PendingPayment => "pending_payment",
        OrderStatus.PendingConfirmation => "pending_confirmation",
        OrderStatus.Confirmed => "confirmed",
        OrderStatus.Shipping => "shipping",
        OrderStatus.Delivered => "delivered",
        OrderStatus.Cancelled => "cancelled",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    private static string PaymentStatusText(PaymentStatus status) => status switch
    {
        PaymentStatus.Unpaid => "unpaid",
        PaymentStatus.Paid => "paid",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    private sealed record AttemptState(PaymentAttemptStatus Status);

    private sealed record IpnAcknowledgement(
        [property: JsonPropertyName("RspCode")] string RspCode,
        [property: JsonPropertyName("Message")] string Message);

}
