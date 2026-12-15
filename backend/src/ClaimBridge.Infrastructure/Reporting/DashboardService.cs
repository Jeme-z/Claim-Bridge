using ClaimBridge.Application.Cases;
using ClaimBridge.Application.Reporting;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Reporting;

public sealed class DashboardService : IDashboardService
{
    private readonly ClaimBridgeDbContext _dbContext;
    private readonly ICaseService _caseService;

    public DashboardService(ClaimBridgeDbContext dbContext, ICaseService caseService)
    {
        _dbContext = dbContext;
        _caseService = caseService;
    }

    public async Task<ManagementDashboardDto> GetManagementDashboardAsync(CancellationToken ct = default)
    {
        var totalCustomers = await _dbContext.Customers.AsNoTracking().CountAsync(ct);
        var activePolicies = await _dbContext.InsurancePolicies
            .AsNoTracking()
            .CountAsync(p => p.Status == PolicyStatus.Active, ct);

        var claims = await _dbContext.Claims
            .AsNoTracking()
            .Include(c => c.Policy)
            .Select(c => new
            {
                c.Status,
                Category = c.Policy.Category,
                c.ClaimedAmount,
                c.ApprovedAmount,
                c.SubmittedAt,
                c.CreatedAt,
                c.ClosedAt,
                c.UpdatedAt
            })
            .ToListAsync(ct);

        var pendingDocuments = await _dbContext.ClaimDocuments
            .AsNoTracking()
            .CountAsync(d =>
                d.Status == DocumentStatus.Pending ||
                d.Status == DocumentStatus.Received ||
                d.Status == DocumentStatus.UnderVerification ||
                d.Status == DocumentStatus.ReplacementRequired, ct);

        var totalClaims = claims.Count;
        var approvedClaims = claims.Count(c => c.Status == ClaimStatus.Approved || c.Status == ClaimStatus.Closed && c.ApprovedAmount != null);
        var rejectedClaims = claims.Count(c => c.Status == ClaimStatus.Rejected || c.Status == ClaimStatus.Closed && c.ApprovedAmount == null);
        var pendingClaims = claims.Count(c =>
            c.Status != ClaimStatus.Approved &&
            c.Status != ClaimStatus.Rejected &&
            c.Status != ClaimStatus.Closed);

        var totalClaimedAmount = claims.Sum(c => c.ClaimedAmount);
        var totalApprovedAmount = claims.Where(c => c.ApprovedAmount.HasValue).Sum(c => c.ApprovedAmount!.Value);

        var completedClaims = claims
            .Where(c =>
                c.SubmittedAt.HasValue &&
                (c.Status == ClaimStatus.Approved || c.Status == ClaimStatus.Rejected || c.Status == ClaimStatus.Closed))
            .Select(c =>
            {
                var end = c.ClosedAt ?? c.UpdatedAt;
                return Math.Max(0, (end - c.SubmittedAt!.Value).TotalHours);
            })
            .ToList();

        var avgProcessingHours = completedClaims.Count == 0
            ? 0
            : Math.Round(completedClaims.Average(), 1);

        var byStatus = claims
            .GroupBy(c => c.Status)
            .OrderBy(g => (int)g.Key)
            .Select(g => new ChartSeriesPointDto(
                g.Key.ToString(),
                g.Count(),
                g.Sum(x => x.ClaimedAmount)))
            .ToList();

        var byCategory = claims
            .GroupBy(c => c.Category)
            .OrderBy(g => g.Key.ToString())
            .Select(g => new ChartSeriesPointDto(
                g.Key.ToString(),
                g.Count(),
                g.Sum(x => x.ClaimedAmount)))
            .ToList();

        var monthlyTrends = claims
            .GroupBy(c => new { Year = (c.SubmittedAt ?? c.CreatedAt).Year, Month = (c.SubmittedAt ?? c.CreatedAt).Month })
            .OrderBy(g => g.Key.Year)
            .ThenBy(g => g.Key.Month)
            .TakeLast(6)
            .Select(g => new MonthlyTrendPointDto(
                $"{g.Key.Year}-{g.Key.Month:D2}",
                g.Count(),
                g.Count(x => x.Status == ClaimStatus.Approved || (x.Status == ClaimStatus.Closed && x.ApprovedAmount != null)),
                g.Count(x => x.Status == ClaimStatus.Rejected),
                g.Where(x => x.ApprovedAmount.HasValue).Sum(x => x.ApprovedAmount!.Value)))
            .ToList();

        var workloads = (await _caseService.GetWorkloadAsync(ct))
            .OrderByDescending(w => w.OpenCases + w.ActiveClaims)
            .Take(8)
            .ToList();

        return new ManagementDashboardDto(
            totalCustomers,
            activePolicies,
            totalClaims,
            pendingClaims,
            approvedClaims,
            rejectedClaims,
            pendingDocuments,
            totalClaimedAmount,
            totalApprovedAmount,
            avgProcessingHours,
            byStatus,
            byCategory,
            monthlyTrends,
            workloads);
    }

    public async Task<EmployeeDashboardDto> GetEmployeeDashboardAsync(int userId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        var assignedClaimsQuery = _dbContext.Claims
            .AsNoTracking()
            .Where(c =>
                c.AssignedToUserId == userId &&
                c.Status != ClaimStatus.Closed);

        var assignedClaimsCount = await assignedClaimsQuery.CountAsync(ct);
        var assignedClaims = await assignedClaimsQuery
            .OrderByDescending(c => c.Priority)
            .ThenByDescending(c => c.UpdatedAt)
            .Take(6)
            .Select(c => new DashboardQueueItemDto(
                c.Id,
                c.ClaimNumber,
                c.Title,
                c.Status.ToString(),
                c.Priority.ToString(),
                c.UpdatedAt))
            .ToListAsync(ct);

        var casesQuery = _dbContext.OperationalCases
            .AsNoTracking()
            .Where(c =>
                c.AssignedToUserId == userId &&
                c.Status != CaseStatus.Resolved &&
                c.Status != CaseStatus.Closed);

        var openCasesCount = await casesQuery.CountAsync(ct);
        var overdueCasesCount = await casesQuery.CountAsync(c => c.DueDate.HasValue && c.DueDate.Value < now, ct);

        var attentionCases = await casesQuery
            .OrderBy(c => c.DueDate ?? DateTime.MaxValue)
            .ThenByDescending(c => c.Priority)
            .Take(6)
            .Select(c => new DashboardQueueItemDto(
                c.Id,
                c.CaseNumber,
                c.Title,
                c.Status.ToString(),
                c.Priority.ToString(),
                c.DueDate ?? c.CreatedAt))
            .ToListAsync(ct);

        var docsQuery = _dbContext.ClaimDocuments
            .AsNoTracking()
            .Where(d =>
                d.Status != DocumentStatus.Verified &&
                d.Status != DocumentStatus.Rejected &&
                (d.AssignedVerifierUserId == userId || d.AssignedVerifierUserId == null));

        var pendingDocsCount = await docsQuery.CountAsync(ct);
        var pendingDocs = await docsQuery
            .OrderByDescending(d => d.AssignedVerifierUserId == userId)
            .ThenBy(d => d.UploadedAt)
            .Take(6)
            .Select(d => new DashboardQueueItemDto(
                d.Id,
                $"DOC-{d.Id:D5}",
                d.OriginalFileName,
                d.Status.ToString(),
                d.Category.ToString(),
                d.UploadedAt))
            .ToListAsync(ct);

        var openTicketsCount = await _dbContext.SupportTickets
            .AsNoTracking()
            .CountAsync(t =>
                t.AssignedToUserId == userId &&
                t.Status != TicketStatus.Resolved &&
                t.Status != TicketStatus.Closed, ct);

        var recentActivities = await _dbContext.AuditLogs
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.OccurredAt)
            .Take(8)
            .Select(a => new EmployeeActivityDto(a.Id, a.Action, a.EntityType, a.EntityId, a.OccurredAt))
            .ToListAsync(ct);

        return new EmployeeDashboardDto(
            assignedClaimsCount,
            openCasesCount,
            overdueCasesCount,
            pendingDocsCount,
            openTicketsCount,
            assignedClaims,
            attentionCases,
            pendingDocs,
            recentActivities);
    }
}
