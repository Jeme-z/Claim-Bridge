using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Enums;

namespace ClaimBridge.Application.Audit;

public sealed record AuditLogDto(
    long Id,
    int? UserId,
    string? UserEmail,
    string? ActorName,
    string Action,
    string EntityType,
    string EntityId,
    string? OldValuesJson,
    string? NewValuesJson,
    string? IpAddress,
    string? CorrelationId,
    DateTime OccurredAt);

public sealed record DocumentAccessAuditDto(
    long Id,
    int DocumentId,
    string DocumentFileName,
    int? ClaimId,
    string? ClaimNumber,
    int AccessedByUserId,
    string AccessedByName,
    DocumentAccessType AccessType,
    string? IpAddress,
    DateTime AccessedAt);

public sealed record ClaimStatusAuditDto(
    int Id,
    int ClaimId,
    string ClaimNumber,
    ClaimStatus FromStatus,
    ClaimStatus ToStatus,
    int ChangedByUserId,
    string ChangedByName,
    string? Reason,
    DateTime ChangedAt);

public interface IAuditService
{
    Task<PagedResult<AuditLogDto>> SearchLogsAsync(
        string? search,
        string? action,
        string? entityType,
        int? userId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<PagedResult<DocumentAccessAuditDto>> SearchDocumentAccessAsync(
        string? search,
        DocumentAccessType? accessType,
        int? documentId,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<PagedResult<ClaimStatusAuditDto>> SearchClaimHistoryAsync(
        string? search,
        int? claimId,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
