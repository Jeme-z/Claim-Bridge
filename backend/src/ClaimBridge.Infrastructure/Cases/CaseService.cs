using System.Text.Json;
using ClaimBridge.Application.Cases;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Cases;

public sealed class CaseService : ICaseService
{
    private readonly ClaimBridgeDbContext _dbContext;

    public CaseService(ClaimBridgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<CaseListItemDto>> SearchAsync(
        string? search,
        CaseStatus? status,
        CasePriority? priority,
        int? assignedToUserId,
        int? claimId,
        bool overdueOnly,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);
        var now = DateTime.UtcNow;

        var query = _dbContext.OperationalCases
            .AsNoTracking()
            .Include(c => c.Claim)
            .Include(c => c.Customer)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c =>
                c.CaseNumber.Contains(term) ||
                c.Title.Contains(term) ||
                c.Category.Contains(term) ||
                (c.Claim != null && c.Claim.ClaimNumber.Contains(term)) ||
                (c.Customer != null && c.Customer.FullName.Contains(term)));
        }

        if (status.HasValue)
        {
            query = query.Where(c => c.Status == status.Value);
        }

        if (priority.HasValue)
        {
            query = query.Where(c => c.Priority == priority.Value);
        }

        if (assignedToUserId.HasValue)
        {
            query = query.Where(c => c.AssignedToUserId == assignedToUserId.Value);
        }

        if (claimId.HasValue)
        {
            query = query.Where(c => c.ClaimId == claimId.Value);
        }

        if (overdueOnly)
        {
            query = query.Where(c =>
                c.DueDate.HasValue &&
                c.DueDate.Value < now &&
                c.Status != CaseStatus.Resolved &&
                c.Status != CaseStatus.Closed);
        }

        var totalCount = await query.CountAsync(ct);

        var rawItems = await query
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(c => new
            {
                c.Id,
                c.CaseNumber,
                c.ClaimId,
                ClaimNumber = c.Claim != null ? c.Claim.ClaimNumber : null,
                c.CustomerId,
                CustomerCode = c.Customer != null ? c.Customer.CustomerCode : null,
                CustomerName = c.Customer != null ? c.Customer.FullName : null,
                c.Title,
                c.Category,
                c.Priority,
                c.Status,
                c.AssignedToUserId,
                c.EscalatedToUserId,
                c.DueDate,
                c.CreatedAt
            })
            .ToListAsync(ct);

        var userIds = rawItems
            .SelectMany(x => new[] { x.AssignedToUserId, x.EscalatedToUserId })
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var userNames = userIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var items = rawItems.Select(x => new CaseListItemDto(
            x.Id,
            x.CaseNumber,
            x.ClaimId,
            x.ClaimNumber,
            x.CustomerId,
            x.CustomerCode,
            x.CustomerName,
            x.Title,
            x.Category,
            x.Priority,
            x.Status,
            x.AssignedToUserId,
            x.AssignedToUserId.HasValue ? userNames.GetValueOrDefault(x.AssignedToUserId.Value) : null,
            x.EscalatedToUserId,
            x.EscalatedToUserId.HasValue ? userNames.GetValueOrDefault(x.EscalatedToUserId.Value) : null,
            x.DueDate,
            IsCaseOverdue(x.DueDate, x.Status, now),
            x.CreatedAt)).ToList();

        return new PagedResult<CaseListItemDto>(items, totalCount, safePage, safePageSize);
    }

    public async Task<CaseDetailDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var opCase = await _dbContext.OperationalCases
            .AsNoTracking()
            .Include(c => c.Claim)
            .Include(c => c.Customer)
            .Include(c => c.Comments)
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Operational case #{id} was not found.", "case_not_found");

        var userIds = opCase.Comments.Select(cm => cm.AuthorUserId).ToHashSet();
        if (opCase.AssignedToUserId.HasValue) userIds.Add(opCase.AssignedToUserId.Value);
        if (opCase.EscalatedToUserId.HasValue) userIds.Add(opCase.EscalatedToUserId.Value);

        var userNames = userIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var comments = opCase.Comments
            .OrderByDescending(cm => cm.CreatedAt)
            .ThenByDescending(cm => cm.Id)
            .Select(cm => new CaseCommentDto(
                cm.Id,
                cm.AuthorUserId,
                userNames.GetValueOrDefault(cm.AuthorUserId, $"User #{cm.AuthorUserId}"),
                cm.IsInternal,
                cm.CommentText,
                cm.CreatedAt))
            .ToList();

        var now = DateTime.UtcNow;

        return new CaseDetailDto(
            opCase.Id,
            opCase.CaseNumber,
            opCase.ClaimId,
            opCase.Claim?.ClaimNumber,
            opCase.CustomerId,
            opCase.Customer?.CustomerCode,
            opCase.Customer?.FullName,
            opCase.Title,
            opCase.Description,
            opCase.Category,
            opCase.Priority,
            opCase.Status,
            opCase.AssignedToUserId,
            opCase.AssignedToUserId.HasValue ? userNames.GetValueOrDefault(opCase.AssignedToUserId.Value) : null,
            opCase.EscalatedToUserId,
            opCase.EscalatedToUserId.HasValue ? userNames.GetValueOrDefault(opCase.EscalatedToUserId.Value) : null,
            opCase.DueDate,
            IsCaseOverdue(opCase.DueDate, opCase.Status, now),
            Convert.ToBase64String(opCase.RowVersion),
            opCase.CreatedAt,
            opCase.UpdatedAt,
            comments);
    }

    public async Task<IReadOnlyList<EmployeeWorkloadDto>> GetWorkloadAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        var employees = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.EmployeeCode, u.FullName, u.JobTitle })
            .ToListAsync(ct);

        var activeCases = await _dbContext.OperationalCases
            .AsNoTracking()
            .Where(c => c.AssignedToUserId != null && c.Status != CaseStatus.Resolved && c.Status != CaseStatus.Closed)
            .Select(c => new { UserId = c.AssignedToUserId!.Value, c.Status, c.DueDate })
            .ToListAsync(ct);

        var activeClaimsByUser = await _dbContext.Claims
            .AsNoTracking()
            .Where(cl =>
                cl.AssignedToUserId != null &&
                cl.Status != ClaimStatus.Approved &&
                cl.Status != ClaimStatus.Rejected &&
                cl.Status != ClaimStatus.Closed)
            .GroupBy(cl => cl.AssignedToUserId!.Value)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);

        var caseGroups = activeCases
            .GroupBy(c => c.UserId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return employees.Select(emp =>
        {
            var cases = caseGroups.GetValueOrDefault(emp.Id) ?? [];
            return new EmployeeWorkloadDto(
                emp.Id,
                emp.EmployeeCode,
                emp.FullName,
                emp.JobTitle,
                OpenCases: cases.Count,
                EscalatedCases: cases.Count(c => c.Status == CaseStatus.Escalated),
                OverdueCases: cases.Count(c => c.DueDate.HasValue && c.DueDate.Value < now),
                ActiveClaims: activeClaimsByUser.GetValueOrDefault(emp.Id, 0));
        }).ToList();
    }

    public async Task<IReadOnlyList<AssigneeOptionDto>> GetAssigneesAsync(CancellationToken ct = default)
    {
        return await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new AssigneeOptionDto(u.Id, u.EmployeeCode, u.FullName, u.JobTitle))
            .ToListAsync(ct);
    }

    public async Task<CaseDetailDto> CreateAsync(
        CreateCaseRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        int? resolvedCustomerId = request.CustomerId;

        if (request.ClaimId.HasValue)
        {
            var claim = await _dbContext.Claims
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.ClaimId.Value, ct)
                ?? throw new NotFoundException($"Claim #{request.ClaimId.Value} was not found.", "claim_not_found");

            if (resolvedCustomerId.HasValue && resolvedCustomerId.Value != claim.CustomerId)
            {
                throw new BusinessRuleException(
                    "Linked claim does not belong to the selected customer.",
                    "claim_customer_mismatch");
            }

            resolvedCustomerId ??= claim.CustomerId;
        }

        if (resolvedCustomerId.HasValue)
        {
            var customerExists = await _dbContext.Customers.AnyAsync(c => c.Id == resolvedCustomerId.Value, ct);
            if (!customerExists)
            {
                throw new NotFoundException($"Customer #{resolvedCustomerId.Value} was not found.", "customer_not_found");
            }
        }

        if (request.AssignedToUserId.HasValue)
        {
            await EnsureActiveEmployeeAsync(request.AssignedToUserId.Value, "invalid_assignee", ct);
        }

        var now = DateTime.UtcNow;
        var nextSeq = (await _dbContext.OperationalCases.MaxAsync(c => (int?)c.Id, ct) ?? 0) + 1;
        var caseNumber = $"CASE-{now.Year}-{nextSeq:D5}";

        var opCase = new OperationalCase
        {
            CaseNumber = caseNumber,
            ClaimId = request.ClaimId,
            CustomerId = resolvedCustomerId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Category = request.Category.Trim(),
            Priority = request.Priority,
            Status = CaseStatus.Open,
            AssignedToUserId = request.AssignedToUserId,
            CreatedByUserId = actorUserId,
            DueDate = request.DueDate?.ToUniversalTime(),
            CreatedAt = now,
            UpdatedAt = now
        };

        _dbContext.OperationalCases.Add(opCase);
        await _dbContext.SaveChangesAsync(ct);

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "CaseCreated",
            EntityType = "OperationalCase",
            EntityId = opCase.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new
            {
                opCase.CaseNumber,
                opCase.Title,
                opCase.Priority,
                opCase.AssignedToUserId,
                opCase.DueDate
            }),
            IpAddress = ipAddress,
            OccurredAt = now
        });
        await _dbContext.SaveChangesAsync(ct);

        return await GetByIdAsync(opCase.Id, ct);
    }

    public async Task<CaseDetailDto> AssignAsync(
        int id,
        AssignCaseRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var opCase = await _dbContext.OperationalCases.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Operational case #{id} was not found.", "case_not_found");

        if (request.AssignedToUserId.HasValue)
        {
            await EnsureActiveEmployeeAsync(request.AssignedToUserId.Value, "invalid_assignee", ct);
        }

        ApplyRowVersion(opCase, request.RowVersion);

        var oldAssignee = opCase.AssignedToUserId;
        opCase.AssignedToUserId = request.AssignedToUserId;
        if (opCase.Status == CaseStatus.Open && request.AssignedToUserId.HasValue)
        {
            opCase.Status = CaseStatus.InProgress;
        }
        opCase.UpdatedAt = DateTime.UtcNow;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = oldAssignee.HasValue ? "CaseReassigned" : "CaseAssigned",
            EntityType = "OperationalCase",
            EntityId = opCase.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(new { AssignedToUserId = oldAssignee }),
            NewValuesJson = JsonSerializer.Serialize(new { opCase.AssignedToUserId, opCase.Status }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(opCase.Id, ct);
    }

    public async Task<CaseDetailDto> UpdateStatusAsync(
        int id,
        UpdateCaseStatusRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        if (request.Status == CaseStatus.Escalated)
        {
            throw new BusinessRuleException(
                "Use the dedicated Escalation workflow to escalate a case.",
                "use_escalation_endpoint");
        }

        var opCase = await _dbContext.OperationalCases.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Operational case #{id} was not found.", "case_not_found");

        ApplyRowVersion(opCase, request.RowVersion);

        var now = DateTime.UtcNow;
        var oldStatus = opCase.Status;
        opCase.Status = request.Status;
        opCase.UpdatedAt = now;

        if (!string.IsNullOrWhiteSpace(request.Comment))
        {
            _dbContext.CaseComments.Add(new CaseComment
            {
                CaseId = opCase.Id,
                AuthorUserId = actorUserId,
                IsInternal = true,
                CommentText = $"[Status: {oldStatus} -> {request.Status}] {request.Comment.Trim()}",
                CreatedAt = now
            });
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "CaseStatusUpdated",
            EntityType = "OperationalCase",
            EntityId = opCase.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(new { Status = oldStatus }),
            NewValuesJson = JsonSerializer.Serialize(new { Status = opCase.Status }),
            IpAddress = ipAddress,
            OccurredAt = now
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(opCase.Id, ct);
    }

    public async Task<CaseDetailDto> EscalateAsync(
        int id,
        EscalateCaseRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var opCase = await _dbContext.OperationalCases.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Operational case #{id} was not found.", "case_not_found");

        if (opCase.Status == CaseStatus.Closed)
        {
            throw new BusinessRuleException("Cannot escalate a closed case.", "case_already_closed");
        }

        await EnsureActiveEmployeeAsync(request.EscalatedToUserId, "invalid_escalation_target", ct);
        ApplyRowVersion(opCase, request.RowVersion);

        var now = DateTime.UtcNow;
        opCase.Status = CaseStatus.Escalated;
        opCase.EscalatedToUserId = request.EscalatedToUserId;
        opCase.AssignedToUserId = request.EscalatedToUserId;
        opCase.UpdatedAt = now;

        _dbContext.CaseComments.Add(new CaseComment
        {
            CaseId = opCase.Id,
            AuthorUserId = actorUserId,
            IsInternal = true,
            CommentText = $"[ESCALATED] {request.Reason.Trim()}",
            CreatedAt = now
        });

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "CaseEscalated",
            EntityType = "OperationalCase",
            EntityId = opCase.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new
            {
                opCase.EscalatedToUserId,
                Reason = request.Reason.Trim()
            }),
            IpAddress = ipAddress,
            OccurredAt = now
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(opCase.Id, ct);
    }

    public async Task<CaseDetailDto> AddCommentAsync(
        int id,
        AddCaseCommentRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var opCase = await _dbContext.OperationalCases.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Operational case #{id} was not found.", "case_not_found");

        var now = DateTime.UtcNow;
        _dbContext.CaseComments.Add(new CaseComment
        {
            CaseId = opCase.Id,
            AuthorUserId = actorUserId,
            IsInternal = request.IsInternal,
            CommentText = request.CommentText.Trim(),
            CreatedAt = now
        });
        opCase.UpdatedAt = now;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "CaseCommentAdded",
            EntityType = "OperationalCase",
            EntityId = opCase.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { request.IsInternal }),
            IpAddress = ipAddress,
            OccurredAt = now
        });

        await _dbContext.SaveChangesAsync(ct);
        return await GetByIdAsync(opCase.Id, ct);
    }

    private async Task EnsureActiveEmployeeAsync(int userId, string errorCode, CancellationToken ct)
    {
        var exists = await _dbContext.Users.AnyAsync(u => u.Id == userId && u.IsActive, ct);
        if (!exists)
        {
            throw new BusinessRuleException("Selected employee does not exist or is inactive.", errorCode);
        }
    }

    private static bool IsCaseOverdue(DateTime? dueDate, CaseStatus status, DateTime now) =>
        dueDate.HasValue &&
        dueDate.Value < now &&
        status is not (CaseStatus.Resolved or CaseStatus.Closed);

    private void ApplyRowVersion(OperationalCase opCase, string rowVersionBase64)
    {
        try
        {
            var bytes = Convert.FromBase64String(rowVersionBase64);
            _dbContext.Entry(opCase).Property(c => c.RowVersion).OriginalValue = bytes;
        }
        catch (FormatException)
        {
            throw new BusinessRuleException("Invalid concurrency token format.", "invalid_row_version");
        }
    }

    private async Task SaveWithConcurrencyCheckAsync(CancellationToken ct)
    {
        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException(
                "This operational case was modified by another employee. Reload and try again.",
                "concurrency_conflict");
        }
    }
}
