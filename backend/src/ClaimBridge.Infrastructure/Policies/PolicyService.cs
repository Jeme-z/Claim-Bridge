using System.Text.Json;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Application.Customers;
using ClaimBridge.Application.Policies;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Policies;

public sealed class PolicyService : IPolicyService
{
    private readonly ClaimBridgeDbContext _dbContext;

    public PolicyService(ClaimBridgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<PolicyListItemDto>> SearchAsync(
        string? search,
        PolicyCategory? category,
        PolicyStatus? status,
        int? customerId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.InsurancePolicies
            .AsNoTracking()
            .Include(p => p.Customer)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p =>
                p.PolicyNumber.Contains(term) ||
                p.PlanName.Contains(term) ||
                p.Customer.FullName.Contains(term) ||
                p.Customer.CustomerCode.Contains(term));
        }

        if (category.HasValue)
        {
            query = query.Where(p => p.Category == category.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(p => p.Status == status.Value);
        }

        if (customerId.HasValue)
        {
            query = query.Where(p => p.CustomerId == customerId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(p => new PolicyListItemDto(
                p.Id,
                p.PolicyNumber,
                p.CustomerId,
                p.Customer.CustomerCode,
                p.Customer.FullName,
                p.Category,
                p.PlanName,
                p.CoverageAmount,
                p.PremiumAmount,
                p.StartDate,
                p.ExpiryDate,
                p.Status,
                p.Claims.Count))
            .ToListAsync(ct);

        return new PagedResult<PolicyListItemDto>(items, totalCount, safePage, safePageSize);
    }

    public async Task<PolicyDetailDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var policy = await _dbContext.InsurancePolicies
            .AsNoTracking()
            .Include(p => p.Customer)
            .Include(p => p.Claims)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException($"Policy #{id} was not found.", "policy_not_found");

        var claims = policy.Claims
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new CustomerClaimSummaryDto(
                c.Id,
                c.ClaimNumber,
                policy.PolicyNumber,
                c.Title,
                c.ClaimedAmount,
                c.ApprovedAmount,
                c.Priority,
                c.Status,
                c.CreatedAt))
            .ToList();

        return new PolicyDetailDto(
            policy.Id,
            policy.PolicyNumber,
            policy.CustomerId,
            policy.Customer.CustomerCode,
            policy.Customer.FullName,
            policy.Customer.Email,
            policy.Category,
            policy.PlanName,
            policy.CoverageAmount,
            policy.PremiumAmount,
            policy.StartDate,
            policy.ExpiryDate,
            policy.Status,
            Convert.ToBase64String(policy.RowVersion),
            policy.CreatedAt,
            policy.UpdatedAt,
            claims);
    }

    public async Task<PolicyDetailDto> CreateAsync(
        CreatePolicyRequest request,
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
                $"Cannot issue a new policy for customer '{customer.CustomerCode}' because their status is '{customer.Status}'.",
                "customer_not_active");
        }

        if (request.PremiumAmount > request.CoverageAmount)
        {
            throw new BusinessRuleException(
                "Annual premium amount cannot exceed total policy coverage amount.",
                "invalid_premium_coverage_ratio");
        }

        var prefix = request.Category switch
        {
            PolicyCategory.Motor => "MTR",
            PolicyCategory.Health => "HLT",
            PolicyCategory.Property => "PRP",
            PolicyCategory.Travel => "TRV",
            _ => "GEN"
        };

        var nextSeq = (await _dbContext.InsurancePolicies.MaxAsync(p => (int?)p.Id, ct) ?? 0) + 1;
        var now = DateTime.UtcNow;
        var policyNumber = $"POL-{prefix}-{now.Year}-{nextSeq:D5}";

        var policy = new InsurancePolicy
        {
            PolicyNumber = policyNumber,
            CustomerId = customer.Id,
            Category = request.Category,
            PlanName = request.PlanName.Trim(),
            CoverageAmount = decimal.Round(request.CoverageAmount, 2, MidpointRounding.AwayFromZero),
            PremiumAmount = decimal.Round(request.PremiumAmount, 2, MidpointRounding.AwayFromZero),
            StartDate = request.StartDate.Date,
            ExpiryDate = request.ExpiryDate.Date,
            Status = PolicyStatus.Active,
            CreatedByUserId = actorUserId,
            CreatedAt = now,
            UpdatedAt = now
        };

        _dbContext.InsurancePolicies.Add(policy);
        await _dbContext.SaveChangesAsync(ct);

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "PolicyCreated",
            EntityType = "InsurancePolicy",
            EntityId = policy.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new
            {
                policy.PolicyNumber,
                policy.CustomerId,
                policy.Category,
                policy.CoverageAmount,
                policy.PremiumAmount
            }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync(ct);

        return await GetByIdAsync(policy.Id, ct);
    }

    public async Task<PolicyDetailDto> UpdateAsync(
        int id,
        UpdatePolicyRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        if (request.PremiumAmount > request.CoverageAmount)
        {
            throw new BusinessRuleException(
                "Annual premium amount cannot exceed total policy coverage amount.",
                "invalid_premium_coverage_ratio");
        }

        var policy = await _dbContext.InsurancePolicies.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException($"Policy #{id} was not found.", "policy_not_found");

        ApplyRowVersion(policy, request.RowVersion);

        policy.PlanName = request.PlanName.Trim();
        policy.CoverageAmount = decimal.Round(request.CoverageAmount, 2, MidpointRounding.AwayFromZero);
        policy.PremiumAmount = decimal.Round(request.PremiumAmount, 2, MidpointRounding.AwayFromZero);
        policy.StartDate = request.StartDate.Date;
        policy.ExpiryDate = request.ExpiryDate.Date;
        policy.UpdatedAt = DateTime.UtcNow;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "PolicyUpdated",
            EntityType = "InsurancePolicy",
            EntityId = policy.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new
            {
                policy.PlanName,
                policy.CoverageAmount,
                policy.PremiumAmount,
                policy.StartDate,
                policy.ExpiryDate
            }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(policy.Id, ct);
    }

    public async Task<PolicyDetailDto> UpdateStatusAsync(
        int id,
        UpdatePolicyStatusRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var policy = await _dbContext.InsurancePolicies.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException($"Policy #{id} was not found.", "policy_not_found");

        ApplyRowVersion(policy, request.RowVersion);

        var oldStatus = policy.Status;
        policy.Status = request.Status;
        policy.UpdatedAt = DateTime.UtcNow;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "PolicyStatusUpdated",
            EntityType = "InsurancePolicy",
            EntityId = policy.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(new { Status = oldStatus }),
            NewValuesJson = JsonSerializer.Serialize(new { Status = policy.Status }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(policy.Id, ct);
    }

    private void ApplyRowVersion(InsurancePolicy policy, string rowVersionBase64)
    {
        try
        {
            var bytes = Convert.FromBase64String(rowVersionBase64);
            _dbContext.Entry(policy).Property(p => p.RowVersion).OriginalValue = bytes;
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
                "This policy was modified by another employee. Reload the record and try again.",
                "concurrency_conflict");
        }
    }
}
