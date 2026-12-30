using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Dtos.Admin;

public sealed record ResolvePaymentReconciliationRequest(string? ResolutionNote);

public sealed record AdminPaymentReconciliationPageDto<T>(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<T> Items);

public sealed record AdminReconciliationPaymentDto(
    int Id,
    string Provider,
    string Status,
    long Amount,
    string TxnRef,
    string? ProviderTransactionNo,
    DateTime CreatedAt,
    DateTime? PaidAt);

public sealed record AdminPaymentReconciliationDto(
    int Id,
    int OrderId,
    string OrderNumber,
    string Status,
    DateTime CreatedAt,
    DateTime? ResolvedAt,
    string? ResolutionNote,
    string? ResolvedByUserId,
    AdminReconciliationPaymentDto PrimaryPayment,
    AdminReconciliationPaymentDto DuplicatePayment);

public sealed record AdminCancelledPaymentReconciliationDto(
    int Id,
    int OrderId,
    string OrderNumber,
    string Status,
    DateTime CreatedAt,
    DateTime? ResolvedAt,
    string? ResolutionNote,
    string? ResolvedByUserId,
    AdminReconciliationPaymentDto Payment);
