using System.Text.Json;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Domain.Workflows;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Claims;

public sealed class ClaimService : IClaimService
{
    private readonly ClaimBridgeDbContext _dbContext;

    public ClaimService(ClaimBridgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<ClaimListItemDto>> SearchAsync(
        string? search,
        ClaimStatus? status,
        ClaimPriority? priority,
        int? assignedToUserId,
        int? customerId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Claims
            .AsNoTracking()
            .Include(c => c.Customer)
            .Include(c => c.Policy)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c =>
                c.ClaimNumber.Contains(term) ||
                c.Title.Contains(term) ||
                c.Customer.FullName.Contains(term) ||
                c.Customer.CustomerCode.Contains(term) ||
                c.Policy.PolicyNumber.Contains(term));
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

        if (customerId.HasValue)
        {
            query = query.Where(c => c.CustomerId == customerId.Value);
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
                c.ClaimNumber,
                c.CustomerId,
                CustomerCode = c.Customer.CustomerCode,
                CustomerName = c.Customer.FullName,
                c.PolicyId,
                PolicyNumber = c.Policy.PolicyNumber,
                PolicyCategory = c.Policy.Category,
                c.Title,
                c.ClaimedAmount,
                c.ApprovedAmount,
                c.Priority,
                c.Status,
                c.AssignedToUserId,
                c.IncidentDate,
                c.SubmittedAt,
                c.CreatedAt
            })
            .ToListAsync(ct);

        var assigneeIds = rawItems
            .Where(x => x.AssignedToUserId.HasValue)
            .Select(x => x.AssignedToUserId!.Value)
            .Distinct()
            .ToList();

        var assigneeLookup = assigneeIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => assigneeIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var items = rawItems.Select(x => new ClaimListItemDto(
            x.Id,
            x.ClaimNumber,
            x.CustomerId,
            x.CustomerCode,
            x.CustomerName,
            x.PolicyId,
            x.PolicyNumber,
            x.PolicyCategory,
            x.Title,
            x.ClaimedAmount,
            x.ApprovedAmount,
            x.Priority,
            x.Status,
            x.AssignedToUserId,
            x.AssignedToUserId.HasValue ? assigneeLookup.GetValueOrDefault(x.AssignedToUserId.Value) : null,
            x.IncidentDate,
            x.SubmittedAt,
            x.CreatedAt)).ToList();

        return new PagedResult<ClaimListItemDto>(items, totalCount, safePage, safePageSize);
    }

    public async Task<ClaimDetailDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var claim = await _dbContext.Claims
            .AsNoTracking()
            .Include(c => c.Customer)
            .Include(c => c.Policy)
            .Include(c => c.StatusHistory)
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Claim #{id} was not found.", "claim_not_found");

        var userIds = claim.StatusHistory
            .Select(h => h.ChangedByUserId)
            .Concat(claim.AssignedToUserId.HasValue ? [claim.AssignedToUserId.Value] : Array.Empty<int>())
            .Distinct()
            .ToList();

        var userNames = userIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var historyDtos = claim.StatusHistory
            .OrderByDescending(h => h.ChangedAt)
            .ThenByDescending(h => h.Id)
            .Select(h => new ClaimStatusHistoryDto(
                h.Id,
                h.FromStatus,
                h.ToStatus,
                h.ChangedByUserId,
                userNames.GetValueOrDefault(h.ChangedByUserId, $"User #{h.ChangedByUserId}"),
                h.Reason,
                h.ChangedAt))
            .ToList();

        var allowedNext = ClaimLifecycle.GetAllowedNextStates(claim.Status).ToList();

        return new ClaimDetailDto(
            claim.Id,
            claim.ClaimNumber,
            claim.CustomerId,
            claim.Customer.CustomerCode,
            claim.Customer.FullName,
            claim.PolicyId,
            claim.Policy.PolicyNumber,
            claim.Policy.Category,
            claim.Policy.PlanName,
            claim.Policy.CoverageAmount,
            claim.AssignedToUserId,
            claim.AssignedToUserId.HasValue ? userNames.GetValueOrDefault(claim.AssignedToUserId.Value) : null,
            claim.Title,
            claim.Description,
            claim.IncidentDate,
            claim.SubmittedAt,
            claim.ClaimedAmount,
            claim.ApprovedAmount,
            claim.Priority,
            claim.Status,
            allowedNext,
            claim.ClosedAt,
            Convert.ToBase64String(claim.RowVersion),
            claim.CreatedAt,
            claim.UpdatedAt,
            historyDtos);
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

    public async Task<ClaimDetailDto> CreateAsync(
        CreateClaimRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var customer = await _dbContext.Customers
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId, ct)
            ?? throw new NotFoundException($"Customer #{request.CustomerId} was not found.", "customer_not_found");

        if (customer.Status != CustomerStatus.Active)
        {
            throw new BusinessRuleException(
                $"Cannot file a claim for customer '{customer.CustomerCode}' while status is '{customer.Status}'.",
                "customer_not_active");
        }

        var policy = await _dbContext.InsurancePolicies
            .FirstOrDefaultAsync(p => p.Id == request.PolicyId, ct)
            ?? throw new NotFoundException($"Policy #{request.PolicyId} was not found.", "policy_not_found");

        if (policy.CustomerId != customer.Id)
        {
            throw new BusinessRuleException(
                $"Policy '{policy.PolicyNumber}' does not belong to customer '{customer.CustomerCode}'.",
                "policy_customer_mismatch");
        }

        if (policy.Status != PolicyStatus.Active)
        {
            throw new BusinessRuleException(
                $"Cannot register a claim against policy '{policy.PolicyNumber}' because its status is '{policy.Status}'.",
                "policy_not_active");
        }

        var incidentDate = request.IncidentDate.Date;
        if (incidentDate > DateTime.UtcNow.Date)
        {
            throw new BusinessRuleException("Incident date cannot be in the future.", "invalid_incident_date");
        }

        if (incidentDate < policy.StartDate.Date || incidentDate > policy.ExpiryDate.Date)
        {
            throw new BusinessRuleException(
                $"Incident date must fall within the policy coverage period ({policy.StartDate:yyyy-MM-dd} to {policy.ExpiryDate:yyyy-MM-dd}).",
                "incident_outside_policy_term");
        }

        var claimedAmount = decimal.Round(request.ClaimedAmount, 2, MidpointRounding.AwayFromZero);
        if (claimedAmount > policy.CoverageAmount)
        {
            throw new BusinessRuleException(
                $"Claimed amount ({claimedAmount:N2}) exceeds policy coverage limit ({policy.CoverageAmount:N2}).",
                "claim_exceeds_coverage");
        }

        var now = DateTime.UtcNow;
        var nextSeq = (await _dbContext.Claims.MaxAsync(c => (int?)c.Id, ct) ?? 0) + 1;
        var claimNumber = $"CLM-{now.Year}-{nextSeq:D5}";
        var initialStatus = request.SubmitImmediately ? ClaimStatus.Submitted : ClaimStatus.Draft;

        var claim = new Claim
        {
            ClaimNumber = claimNumber,
            CustomerId = customer.Id,
            PolicyId = policy.Id,
            CreatedByUserId = actorUserId,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            IncidentDate = incidentDate,
            SubmittedAt = request.SubmitImmediately ? now : null,
            ClaimedAmount = claimedAmount,
            Priority = request.Priority,
            Status = initialStatus,
            CreatedAt = now,
            UpdatedAt = now
        };

        claim.StatusHistory.Add(new ClaimStatusHistory
        {
            FromStatus = ClaimStatus.Draft,
            ToStatus = initialStatus,
            ChangedByUserId = actorUserId,
            Reason = request.SubmitImmediately ? "Claim registered and submitted" : "Draft claim saved",
            ChangedAt = now
        });

        _dbContext.Claims.Add(claim);
        await _dbContext.SaveChangesAsync(ct);

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "ClaimCreated",
            EntityType = "Claim",
            EntityId = claim.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new
            {
                claim.ClaimNumber,
                claim.CustomerId,
                claim.PolicyId,
                claim.ClaimedAmount,
                claim.Status
            }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync(ct);

        return await GetByIdAsync(claim.Id, ct);
    }

    public async Task<ClaimDetailDto> UpdateAsync(
        int id,
        UpdateClaimRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var claim = await _dbContext.Claims
            .Include(c => c.Policy)
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Claim #{id} was not found.", "claim_not_found");

        if (claim.Status is not (ClaimStatus.Draft or ClaimStatus.AwaitingDocuments))
        {
            throw new BusinessRuleException(
                $"Claim '{claim.ClaimNumber}' cannot be edited while in '{claim.Status}' status.",
                "claim_edit_locked");
        }

        var incidentDate = request.IncidentDate.Date;
        if (incidentDate > DateTime.UtcNow.Date ||
            incidentDate < claim.Policy.StartDate.Date ||
            incidentDate > claim.Policy.ExpiryDate.Date)
        {
            throw new BusinessRuleException(
                "Incident date must fall within the policy term and cannot be in the future.",
                "invalid_incident_date");
        }

        var claimedAmount = decimal.Round(request.ClaimedAmount, 2, MidpointRounding.AwayFromZero);
        if (claimedAmount > claim.Policy.CoverageAmount)
        {
            throw new BusinessRuleException(
                $"Claimed amount exceeds policy coverage limit ({claim.Policy.CoverageAmount:N2}).",
                "claim_exceeds_coverage");
        }

        ApplyRowVersion(claim, request.RowVersion);

        claim.Title = request.Title.Trim();
        claim.Description = request.Description.Trim();
        claim.IncidentDate = incidentDate;
        claim.ClaimedAmount = claimedAmount;
        claim.Priority = request.Priority;
        claim.UpdatedAt = DateTime.UtcNow;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "ClaimUpdated",
            EntityType = "Claim",
            EntityId = claim.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { claim.Title, claim.ClaimedAmount, claim.Priority }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(claim.Id, ct);
    }

    public async Task<ClaimDetailDto> TransitionStatusAsync(
        int id,
        TransitionClaimStatusRequest request,
        int actorUserId,
        bool canApprove,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var claim = await _dbContext.Claims.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Claim #{id} was not found.", "claim_not_found");

        ClaimLifecycle.EnsureTransitionAllowed(claim.Status, request.TargetStatus);

        if (request.TargetStatus is ClaimStatus.Approved or ClaimStatus.Rejected)
        {
            if (!canApprove)
            {
                throw new ForbiddenException(
                    "Only authorized reviewers or managers with approval permissions can approve or reject a claim.",
                    "approval_permission_required");
            }

            if (string.IsNullOrWhiteSpace(request.Reason))
            {
                throw new BusinessRuleException(
                    "A mandatory decision reason is required when approving or rejecting a claim.",
                    "decision_reason_required");
            }
        }

        ApplyRowVersion(claim, request.RowVersion);

        var now = DateTime.UtcNow;
        var previousStatus = claim.Status;
        claim.Status = request.TargetStatus;
        claim.UpdatedAt = now;

        if (request.TargetStatus == ClaimStatus.Submitted && claim.SubmittedAt is null)
        {
            claim.SubmittedAt = now;
        }

        if (request.TargetStatus == ClaimStatus.Approved && claim.ApprovedAmount is null)
        {
            claim.ApprovedAmount = claim.ClaimedAmount;
        }

        if (request.TargetStatus == ClaimStatus.Closed)
        {
            claim.ClosedAt = now;
        }

        _dbContext.ClaimStatusHistory.Add(new ClaimStatusHistory
        {
            ClaimId = claim.Id,
            FromStatus = previousStatus,
            ToStatus = request.TargetStatus,
            ChangedByUserId = actorUserId,
            Reason = request.Reason?.Trim(),
            ChangedAt = now
        });

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "ClaimStatusTransitioned",
            EntityType = "Claim",
            EntityId = claim.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(new { Status = previousStatus }),
            NewValuesJson = JsonSerializer.Serialize(new { Status = request.TargetStatus, request.Reason }),
            IpAddress = ipAddress,
            OccurredAt = now
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(claim.Id, ct);
    }

    public async Task<ClaimDetailDto> AssignAsync(
        int id,
        AssignClaimRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var claim = await _dbContext.Claims.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Claim #{id} was not found.", "claim_not_found");

        if (request.AssignedToUserId.HasValue)
        {
            var validAssignee = await _dbContext.Users
                .AnyAsync(u => u.Id == request.AssignedToUserId.Value && u.IsActive, ct);
            if (!validAssignee)
            {
                throw new BusinessRuleException(
                    "Selected employee does not exist or is inactive.",
                    "invalid_assignee");
            }
        }

        ApplyRowVersion(claim, request.RowVersion);

        var oldAssignee = claim.AssignedToUserId;
        claim.AssignedToUserId = request.AssignedToUserId;
        claim.UpdatedAt = DateTime.UtcNow;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "ClaimAssigned",
            EntityType = "Claim",
            EntityId = claim.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(new { AssignedToUserId = oldAssignee }),
            NewValuesJson = JsonSerializer.Serialize(new { AssignedToUserId = request.AssignedToUserId }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(claim.Id, ct);
    }

    private void ApplyRowVersion(Claim claim, string rowVersionBase64)
    {
        try
        {
            var bytes = Convert.FromBase64String(rowVersionBase64);
            _dbContext.Entry(claim).Property(c => c.RowVersion).OriginalValue = bytes;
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
                "This claim was modified by another employee. Reload the record and try again.",
                "concurrency_conflict");
        }
    }
}
