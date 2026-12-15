using System.Text.Json;
using ClaimBridge.Application.Approvals;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Authorization;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Domain.Workflows;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Approvals;

public sealed class ApprovalService : IApprovalService
{
    private readonly ClaimBridgeDbContext _dbContext;

    public ApprovalService(ClaimBridgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<PendingApprovalClaimDto>> GetPendingQueueAsync(
        string? search,
        ClaimPriority? priority,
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
            .Include(c => c.Documents)
            .Where(c => c.Status == ClaimStatus.ApprovalPending);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c =>
                c.ClaimNumber.Contains(term) ||
                c.Title.Contains(term) ||
                c.Customer.FullName.Contains(term) ||
                c.Policy.PolicyNumber.Contains(term));
        }

        if (priority.HasValue)
        {
            query = query.Where(c => c.Priority == priority.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var rawItems = await query
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.SubmittedAt ?? c.CreatedAt)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(c => new
            {
                c.Id,
                c.ClaimNumber,
                c.CustomerId,
                CustomerName = c.Customer.FullName,
                PolicyNumber = c.Policy.PolicyNumber,
                PolicyCategory = c.Policy.Category,
                PolicyCoverageAmount = c.Policy.CoverageAmount,
                c.Title,
                c.ClaimedAmount,
                c.Priority,
                c.SubmittedAt,
                c.AssignedToUserId,
                VerifiedDocCount = c.Documents.Count(d => d.Status == DocumentStatus.Verified),
                TotalDocCount = c.Documents.Count,
                c.RowVersion
            })
            .ToListAsync(ct);

        var reviewerIds = rawItems
            .Where(x => x.AssignedToUserId.HasValue)
            .Select(x => x.AssignedToUserId!.Value)
            .Distinct()
            .ToList();

        var reviewerNames = reviewerIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => reviewerIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var items = rawItems.Select(x => new PendingApprovalClaimDto(
            x.Id,
            x.ClaimNumber,
            x.CustomerId,
            x.CustomerName,
            x.PolicyNumber,
            x.PolicyCategory,
            x.PolicyCoverageAmount,
            x.Title,
            x.ClaimedAmount,
            x.Priority,
            x.SubmittedAt,
            x.AssignedToUserId,
            x.AssignedToUserId.HasValue ? reviewerNames.GetValueOrDefault(x.AssignedToUserId.Value) : null,
            x.VerifiedDocCount,
            x.TotalDocCount,
            Convert.ToBase64String(x.RowVersion))).ToList();

        return new PagedResult<PendingApprovalClaimDto>(items, totalCount, safePage, safePageSize);
    }

    public async Task<PagedResult<ApprovalHistoryItemDto>> GetHistoryAsync(
        string? search,
        ApprovalDecision? decision,
        int? claimId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.ClaimApprovals
            .AsNoTracking()
            .Include(a => a.Claim)
                .ThenInclude(c => c.Customer)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(a =>
                a.Claim.ClaimNumber.Contains(term) ||
                a.Claim.Customer.FullName.Contains(term) ||
                a.MandatoryReason.Contains(term));
        }

        if (decision.HasValue)
        {
            query = query.Where(a => a.Decision == decision.Value);
        }

        if (claimId.HasValue)
        {
            query = query.Where(a => a.ClaimId == claimId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var rawItems = await query
            .OrderByDescending(a => a.DecidedAt)
            .ThenByDescending(a => a.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(a => new
            {
                a.Id,
                a.ClaimId,
                ClaimNumber = a.Claim.ClaimNumber,
                CustomerName = a.Claim.Customer.FullName,
                a.ReviewerUserId,
                a.Decision,
                a.DecisionAmount,
                a.MandatoryReason,
                a.DecidedAt
            })
            .ToListAsync(ct);

        var reviewerIds = rawItems.Select(x => x.ReviewerUserId).Distinct().ToList();
        var reviewerNames = reviewerIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => reviewerIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var items = rawItems.Select(x => new ApprovalHistoryItemDto(
            x.Id,
            x.ClaimId,
            x.ClaimNumber,
            x.CustomerName,
            x.ReviewerUserId,
            reviewerNames.GetValueOrDefault(x.ReviewerUserId, $"User #{x.ReviewerUserId}"),
            x.Decision,
            x.DecisionAmount,
            x.MandatoryReason,
            x.DecidedAt)).ToList();

        return new PagedResult<ApprovalHistoryItemDto>(items, totalCount, safePage, safePageSize);
    }

    public async Task<IReadOnlyList<AssigneeOptionDto>> GetEligibleReviewersAsync(CancellationToken ct = default)
    {
        var eligibleUserIds = await (
            from u in _dbContext.Users.AsNoTracking()
            join ur in _dbContext.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in _dbContext.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where u.IsActive &&
                  (r.Name == RoleNames.SystemAdmin ||
                   _dbContext.RolePermissions.Any(rp => rp.RoleId == r.Id && rp.PermissionKey == Permissions.ClaimsApprove))
            select u.Id)
            .Distinct()
            .ToListAsync(ct);

        return await _dbContext.Users
            .AsNoTracking()
            .Where(u => eligibleUserIds.Contains(u.Id))
            .OrderBy(u => u.FullName)
            .Select(u => new AssigneeOptionDto(u.Id, u.EmployeeCode, u.FullName, u.JobTitle))
            .ToListAsync(ct);
    }

    public async Task<PendingApprovalClaimDto> AssignReviewerAsync(
        int claimId,
        AssignApprovalReviewerRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var claim = await _dbContext.Claims
            .Include(c => c.Customer)
            .Include(c => c.Policy)
            .Include(c => c.Documents)
            .FirstOrDefaultAsync(c => c.Id == claimId, ct)
            ?? throw new NotFoundException($"Claim #{claimId} was not found.", "claim_not_found");

        if (claim.Status != ClaimStatus.ApprovalPending)
        {
            throw new BusinessRuleException(
                $"Reviewer assignment is only permitted when claim status is 'ApprovalPending' (current: '{claim.Status}').",
                "claim_not_awaiting_approval");
        }

        if (request.ReviewerUserId.HasValue)
        {
            var eligible = await GetEligibleReviewersAsync(ct);
            if (!eligible.Any(e => e.Id == request.ReviewerUserId.Value))
            {
                throw new BusinessRuleException(
                    "Selected employee does not hold approval permissions or is inactive.",
                    "ineligible_approval_reviewer");
            }
        }

        ApplyRowVersion(claim, request.RowVersion);

        var oldReviewer = claim.AssignedToUserId;
        claim.AssignedToUserId = request.ReviewerUserId;
        claim.UpdatedAt = DateTime.UtcNow;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "ApprovalReviewerAssigned",
            EntityType = "Claim",
            EntityId = claim.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(new { AssignedReviewerUserId = oldReviewer }),
            NewValuesJson = JsonSerializer.Serialize(new { AssignedReviewerUserId = request.ReviewerUserId }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await SaveWithConcurrencyCheckAsync(ct);

        var reviewerName = request.ReviewerUserId.HasValue
            ? await _dbContext.Users.AsNoTracking()
                .Where(u => u.Id == request.ReviewerUserId.Value)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(ct)
            : null;

        return new PendingApprovalClaimDto(
            claim.Id,
            claim.ClaimNumber,
            claim.CustomerId,
            claim.Customer.FullName,
            claim.Policy.PolicyNumber,
            claim.Policy.Category,
            claim.Policy.CoverageAmount,
            claim.Title,
            claim.ClaimedAmount,
            claim.Priority,
            claim.SubmittedAt,
            claim.AssignedToUserId,
            reviewerName,
            claim.Documents.Count(d => d.Status == DocumentStatus.Verified),
            claim.Documents.Count,
            Convert.ToBase64String(claim.RowVersion));
    }

    public async Task<ApprovalHistoryItemDto> DecideAsync(
        int claimId,
        SubmitApprovalDecisionRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var claim = await _dbContext.Claims
            .Include(c => c.Customer)
            .Include(c => c.Policy)
            .FirstOrDefaultAsync(c => c.Id == claimId, ct)
            ?? throw new NotFoundException($"Claim #{claimId} was not found.", "claim_not_found");

        if (claim.Status != ClaimStatus.ApprovalPending)
        {
            throw new BusinessRuleException(
                $"Claim '{claim.ClaimNumber}' cannot receive an approval decision while in '{claim.Status}' status.",
                "claim_not_awaiting_approval");
        }

        var targetClaimStatus = request.Decision switch
        {
            ApprovalDecision.Approved => ClaimStatus.Approved,
            ApprovalDecision.Rejected => ClaimStatus.Rejected,
            ApprovalDecision.ReturnedForReview => ClaimStatus.UnderReview,
            _ => throw new BusinessRuleException("Unsupported approval decision.", "invalid_approval_decision")
        };

        ClaimLifecycle.EnsureTransitionAllowed(claim.Status, targetClaimStatus);

        decimal? approvedAmount = null;
        if (request.Decision == ApprovalDecision.Approved)
        {
            if (!request.DecisionAmount.HasValue || request.DecisionAmount.Value <= 0)
            {
                throw new BusinessRuleException(
                    "Approved payout amount must be greater than zero.",
                    "invalid_approved_amount");
            }

            approvedAmount = decimal.Round(request.DecisionAmount.Value, 2, MidpointRounding.AwayFromZero);

            if (approvedAmount.Value > claim.ClaimedAmount)
            {
                throw new BusinessRuleException(
                    $"Approved amount ({approvedAmount.Value:N2}) cannot exceed claimed amount ({claim.ClaimedAmount:N2}).",
                    "approved_exceeds_claimed");
            }

            if (approvedAmount.Value > claim.Policy.CoverageAmount)
            {
                throw new BusinessRuleException(
                    $"Approved amount ({approvedAmount.Value:N2}) cannot exceed policy coverage ({claim.Policy.CoverageAmount:N2}).",
                    "approved_exceeds_coverage");
            }
        }

        ApplyRowVersion(claim, request.RowVersion);

        var now = DateTime.UtcNow;
        var previousStatus = claim.Status;
        claim.Status = targetClaimStatus;
        claim.ApprovedAmount = approvedAmount;
        claim.UpdatedAt = now;

        var reason = request.MandatoryReason.Trim();

        var approval = new ClaimApproval
        {
            ClaimId = claim.Id,
            ReviewerUserId = actorUserId,
            Decision = request.Decision,
            DecisionAmount = approvedAmount,
            MandatoryReason = reason,
            DecidedAt = now
        };
        _dbContext.ClaimApprovals.Add(approval);

        _dbContext.ClaimStatusHistory.Add(new ClaimStatusHistory
        {
            ClaimId = claim.Id,
            FromStatus = previousStatus,
            ToStatus = targetClaimStatus,
            ChangedByUserId = actorUserId,
            Reason = $"[{request.Decision}] {reason}",
            ChangedAt = now
        });

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "ClaimApprovalDecided",
            EntityType = "Claim",
            EntityId = claim.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(new { Status = previousStatus }),
            NewValuesJson = JsonSerializer.Serialize(new
            {
                Status = targetClaimStatus,
                request.Decision,
                DecisionAmount = approvedAmount,
                MandatoryReason = reason
            }),
            IpAddress = ipAddress,
            OccurredAt = now
        });

        await SaveWithConcurrencyCheckAsync(ct);

        var reviewerName = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == actorUserId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync(ct) ?? $"User #{actorUserId}";

        return new ApprovalHistoryItemDto(
            approval.Id,
            claim.Id,
            claim.ClaimNumber,
            claim.Customer.FullName,
            actorUserId,
            reviewerName,
            approval.Decision,
            approval.DecisionAmount,
            approval.MandatoryReason,
            approval.DecidedAt);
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
                "This claim was updated by another user. Reload the pending approval queue and try again.",
                "concurrency_conflict");
        }
    }
}
