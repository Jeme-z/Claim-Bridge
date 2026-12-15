using ClaimBridge.Application.Audit;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Audit;

public sealed class AuditService : IAuditService
{
    private readonly ClaimBridgeDbContext _dbContext;

    public AuditService(ClaimBridgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<AuditLogDto>> SearchLogsAsync(
        string? search,
        string? action,
        string? entityType,
        int? userId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(a =>
                a.Action.Contains(term) ||
                a.EntityType.Contains(term) ||
                a.EntityId.Contains(term) ||
                (a.UserEmail != null && a.UserEmail.Contains(term)) ||
                (a.NewValuesJson != null && a.NewValuesJson.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(action))
        {
            query = query.Where(a => a.Action == action.Trim());
        }

        if (!string.IsNullOrWhiteSpace(entityType))
        {
            query = query.Where(a => a.EntityType == entityType.Trim());
        }

        if (userId.HasValue)
        {
            query = query.Where(a => a.UserId == userId.Value);
        }

        if (fromUtc.HasValue)
        {
            query = query.Where(a => a.OccurredAt >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(a => a.OccurredAt <= toUtc.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(a => a.OccurredAt)
            .ThenByDescending(a => a.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(ct);

        var actorIds = rows.Where(r => r.UserId.HasValue).Select(r => r.UserId!.Value).Distinct().ToList();
        var actorMap = actorIds.Count == 0
            ? new Dictionary<int, (string Name, string? Email)>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => actorIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => (Name: u.FullName, Email: u.Email), ct);

        var items = rows.Select(r =>
        {
            string? actorName = null;
            string? resolvedEmail = r.UserEmail;
            if (r.UserId.HasValue && actorMap.TryGetValue(r.UserId.Value, out var info))
            {
                actorName = info.Name;
                resolvedEmail ??= info.Email;
            }

            return new AuditLogDto(
                r.Id,
                r.UserId,
                resolvedEmail,
                actorName,
                r.Action,
                r.EntityType,
                r.EntityId,
                r.OldValuesJson,
                r.NewValuesJson,
                r.IpAddress,
                r.CorrelationId,
                r.OccurredAt);
        }).ToList();

        return new PagedResult<AuditLogDto>(items, totalCount, safePage, safePageSize);
    }

    public async Task<PagedResult<DocumentAccessAuditDto>> SearchDocumentAccessAsync(
        string? search,
        DocumentAccessType? accessType,
        int? documentId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.DocumentAccessLogs
            .AsNoTracking()
            .Include(d => d.Document)
                .ThenInclude(doc => doc.Claim)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(d =>
                d.Document.OriginalFileName.Contains(term) ||
                (d.Document.Claim != null && d.Document.Claim.ClaimNumber.Contains(term)));
        }

        if (accessType.HasValue)
        {
            query = query.Where(d => d.AccessType == accessType.Value);
        }

        if (documentId.HasValue)
        {
            query = query.Where(d => d.DocumentId == documentId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(d => d.AccessedAt)
            .ThenByDescending(d => d.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(d => new
            {
                d.Id,
                d.DocumentId,
                DocumentFileName = d.Document.OriginalFileName,
                ClaimId = d.Document.ClaimId,
                ClaimNumber = d.Document.Claim != null ? d.Document.Claim.ClaimNumber : null,
                d.AccessedByUserId,
                d.AccessType,
                d.IpAddress,
                d.AccessedAt
            })
            .ToListAsync(ct);

        var userIds = rows.Select(r => r.AccessedByUserId).Distinct().ToList();
        var userNames = userIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var items = rows.Select(r => new DocumentAccessAuditDto(
            r.Id,
            r.DocumentId,
            r.DocumentFileName,
            r.ClaimId,
            r.ClaimNumber,
            r.AccessedByUserId,
            userNames.GetValueOrDefault(r.AccessedByUserId, $"User #{r.AccessedByUserId}"),
            r.AccessType,
            r.IpAddress,
            r.AccessedAt)).ToList();

        return new PagedResult<DocumentAccessAuditDto>(items, totalCount, safePage, safePageSize);
    }

    public async Task<PagedResult<ClaimStatusAuditDto>> SearchClaimHistoryAsync(
        string? search,
        int? claimId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.ClaimStatusHistory
            .AsNoTracking()
            .Include(h => h.Claim)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(h =>
                h.Claim.ClaimNumber.Contains(term) ||
                (h.Reason != null && h.Reason.Contains(term)));
        }

        if (claimId.HasValue)
        {
            query = query.Where(h => h.ClaimId == claimId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(h => h.ChangedAt)
            .ThenByDescending(h => h.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(h => new
            {
                h.Id,
                h.ClaimId,
                ClaimNumber = h.Claim.ClaimNumber,
                h.FromStatus,
                h.ToStatus,
                h.ChangedByUserId,
                h.Reason,
                h.ChangedAt
            })
            .ToListAsync(ct);

        var userIds = rows.Select(r => r.ChangedByUserId).Distinct().ToList();
        var userNames = userIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var items = rows.Select(r => new ClaimStatusAuditDto(
            r.Id,
            r.ClaimId,
            r.ClaimNumber,
            r.FromStatus,
            r.ToStatus,
            r.ChangedByUserId,
            userNames.GetValueOrDefault(r.ChangedByUserId, $"User #{r.ChangedByUserId}"),
            r.Reason,
            r.ChangedAt)).ToList();

        return new PagedResult<ClaimStatusAuditDto>(items, totalCount, safePage, safePageSize);
    }
}
