using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Admin;
using ElectronicsStore.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = AppRoles.Admin)]
[Produces("application/json")]
public sealed class AdminPaymentReconciliationsController(AppDbContext db) : ControllerBase
{
    [HttpGet("payment-reconciliations")]
    public async Task<ActionResult<AdminPaymentReconciliationPageDto<AdminPaymentReconciliationDto>>> ListPaymentCases(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        CancellationToken ct = default)
    {
        var validation = ValidateList(page, pageSize, status, out var parsedStatus, out var offset);
        if (validation is not null) return validation;

        var query = db.PaymentReconciliationCases.AsNoTracking();
        if (parsedStatus.HasValue) query = query.Where(item => item.Status == parsedStatus.Value);
        var totalCount = await query.CountAsync(ct);
        var rows = await query
            .Include(item => item.DuplicatePayment).ThenInclude(payment => payment.Order)
            .Include(item => item.PrimaryPayment)
            .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id)
            .Skip(offset).Take(pageSize)
            .ToListAsync(ct);

        return Ok(new AdminPaymentReconciliationPageDto<AdminPaymentReconciliationDto>(
            page, pageSize, totalCount, rows.Select(ToPaymentCaseDto).ToArray()));
    }

    [HttpGet("payment-reconciliations/{id:int}")]
    public async Task<ActionResult<AdminPaymentReconciliationDto>> GetPaymentCase(int id, CancellationToken ct)
    {
        var item = await db.PaymentReconciliationCases.AsNoTracking()
            .Include(row => row.DuplicatePayment).ThenInclude(payment => payment.Order)
            .Include(row => row.PrimaryPayment)
            .SingleOrDefaultAsync(row => row.Id == id, ct);
        return item is null ? PaymentCaseNotFound() : Ok(ToPaymentCaseDto(item));
    }

    [HttpPost("payment-reconciliations/{id:int}/resolve")]
    public Task<IActionResult> ResolvePaymentCase(
        int id, [FromBody] ResolvePaymentReconciliationRequest? request, CancellationToken ct) =>
        ResolveAsync(db.PaymentReconciliationCases, id, request, ct);

    [HttpGet("cancelled-payment-reconciliations")]
    public async Task<ActionResult<AdminPaymentReconciliationPageDto<AdminCancelledPaymentReconciliationDto>>> ListCancelledPaymentCases(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        CancellationToken ct = default)
    {
        var validation = ValidateList(page, pageSize, status, out var parsedStatus, out var offset);
        if (validation is not null) return validation;

        var query = db.CancelledOrderPaymentReconciliations.AsNoTracking();
        if (parsedStatus.HasValue) query = query.Where(item => item.Status == parsedStatus.Value);
        var totalCount = await query.CountAsync(ct);
        var rows = await query
            .Include(item => item.Payment).ThenInclude(payment => payment.Order)
            .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id)
            .Skip(offset).Take(pageSize)
            .ToListAsync(ct);

        return Ok(new AdminPaymentReconciliationPageDto<AdminCancelledPaymentReconciliationDto>(
            page, pageSize, totalCount, rows.Select(ToCancelledPaymentCaseDto).ToArray()));
    }

    [HttpGet("cancelled-payment-reconciliations/{id:int}")]
    public async Task<ActionResult<AdminCancelledPaymentReconciliationDto>> GetCancelledPaymentCase(int id, CancellationToken ct)
    {
        var item = await db.CancelledOrderPaymentReconciliations.AsNoTracking()
            .Include(row => row.Payment).ThenInclude(payment => payment.Order)
            .SingleOrDefaultAsync(row => row.Id == id, ct);
        return item is null ? CancelledPaymentCaseNotFound() : Ok(ToCancelledPaymentCaseDto(item));
    }

    [HttpPost("cancelled-payment-reconciliations/{id:int}/resolve")]
    public Task<IActionResult> ResolveCancelledPaymentCase(
        int id, [FromBody] ResolvePaymentReconciliationRequest? request, CancellationToken ct) =>
        ResolveAsync(db.CancelledOrderPaymentReconciliations, id, request, ct);

    private async Task<IActionResult> ResolveAsync<TEntity>(
        DbSet<TEntity> cases,
        int id,
        ResolvePaymentReconciliationRequest? request,
        CancellationToken ct)
        where TEntity : class
    {
        var note = request?.ResolutionNote?.Trim();
        if (string.IsNullOrEmpty(note))
            return Invalid("resolutionNote", "Resolution note is required.");
        if (note.Length > 2000)
            return Invalid("resolutionNote", "Resolution note must not exceed 2000 characters.");

        var userId = User.GetUserId();
        if (string.IsNullOrWhiteSpace(userId))
            return ApiProblem.Create(StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "A valid user identity is required.");

        var now = DateTime.UtcNow;
        var updated = cases switch
        {
            DbSet<PaymentReconciliationCase> paymentCases => await paymentCases
                .Where(item => item.Id == id && item.Status == PaymentReconciliationStatus.PendingReview)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.Status, PaymentReconciliationStatus.Resolved)
                    .SetProperty(item => item.ResolvedAt, now)
                    .SetProperty(item => item.ResolutionNote, note)
                    .SetProperty(item => item.ResolvedByUserId, userId), ct),
            DbSet<CancelledOrderPaymentReconciliation> cancelledCases => await cancelledCases
                .Where(item => item.Id == id && item.Status == PaymentReconciliationStatus.PendingReview)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.Status, PaymentReconciliationStatus.Resolved)
                    .SetProperty(item => item.ResolvedAt, now)
                    .SetProperty(item => item.ResolutionNote, note)
                    .SetProperty(item => item.ResolvedByUserId, userId), ct),
            _ => throw new InvalidOperationException("Unsupported reconciliation entity type.")
        };

        if (updated == 1) return NoContent();
        var exists = await cases.AnyAsync(item => EF.Property<int>(item, "Id") == id, ct);
        return exists ? AlreadyResolved() : CaseNotFound();
    }

    private static ObjectResult? ValidateList(
        int page,
        int pageSize,
        string? status,
        out PaymentReconciliationStatus? parsedStatus,
        out int offset)
    {
        parsedStatus = null;
        offset = 0;
        if (page < 1) return Invalid("page", "Page must be at least 1.");
        if (pageSize is < 1 or > 100) return Invalid("pageSize", "Page size must be between 1 and 100.");
        if (!AdminPaginationOffset.TryGetSkipOffset(page, pageSize, out offset))
            return Invalid("page", "The requested page offset is outside the supported range.");

        if (string.IsNullOrWhiteSpace(status)) return null;
        parsedStatus = status.Trim().ToLowerInvariant() switch
        {
            "pendingreview" => PaymentReconciliationStatus.PendingReview,
            "resolved" => PaymentReconciliationStatus.Resolved,
            _ => null
        };
        return parsedStatus.HasValue ? null : Invalid("status", "Status must be pendingReview or resolved.");
    }

    private static AdminPaymentReconciliationDto ToPaymentCaseDto(PaymentReconciliationCase item) => new(
        item.Id, item.OrderId, item.DuplicatePayment.Order.OrderNumber, StatusText(item.Status),
        item.CreatedAt, item.ResolvedAt, item.ResolutionNote, item.ResolvedByUserId,
        ToPaymentDto(item.PrimaryPayment), ToPaymentDto(item.DuplicatePayment));

    private static AdminCancelledPaymentReconciliationDto ToCancelledPaymentCaseDto(CancelledOrderPaymentReconciliation item) => new(
        item.Id, item.OrderId, item.Payment.Order.OrderNumber, StatusText(item.Status),
        item.CreatedAt, item.ResolvedAt, item.ResolutionNote, item.ResolvedByUserId,
        ToPaymentDto(item.Payment));

    private static AdminReconciliationPaymentDto ToPaymentDto(Payment payment) => new(
        payment.Id, payment.Provider, PaymentStatusText(payment.Status), payment.Amount, payment.TxnRef,
        payment.ProviderTransactionNo, payment.CreatedAt, payment.PaidAt);

    private static string StatusText(PaymentReconciliationStatus status) => status switch
    {
        PaymentReconciliationStatus.PendingReview => "pendingReview",
        PaymentReconciliationStatus.Resolved => "resolved",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    private static string PaymentStatusText(PaymentAttemptStatus status) => status switch
    {
        PaymentAttemptStatus.Pending => "pending",
        PaymentAttemptStatus.Succeeded => "succeeded",
        PaymentAttemptStatus.Failed => "failed",
        PaymentAttemptStatus.Cancelled => "cancelled",
        PaymentAttemptStatus.Expired => "expired",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    private static ObjectResult PaymentCaseNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "PAYMENT_RECONCILIATION_NOT_FOUND", "Payment reconciliation case not found.");

    private static ObjectResult CancelledPaymentCaseNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "CANCELLED_PAYMENT_RECONCILIATION_NOT_FOUND", "Cancelled order payment reconciliation case not found.");

    private static ObjectResult CaseNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "RECONCILIATION_NOT_FOUND", "Reconciliation case not found.");

    private static ObjectResult AlreadyResolved() =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "RECONCILIATION_ALREADY_RESOLVED", "Reconciliation case has already been resolved.");

    private static ObjectResult Invalid(string field, string message) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
            new Dictionary<string, string[]> { [field] = [message] });
}
