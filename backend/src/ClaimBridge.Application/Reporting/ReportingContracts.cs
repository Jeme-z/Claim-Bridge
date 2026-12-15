using ClaimBridge.Application.Cases;

namespace ClaimBridge.Application.Reporting;

public sealed record ChartSeriesPointDto(
    string Label,
    int Count,
    decimal Amount);

public sealed record MonthlyTrendPointDto(
    string Month,
    int SubmittedCount,
    int ApprovedCount,
    int RejectedCount,
    decimal ApprovedAmount);

public sealed record ManagementDashboardDto(
    int TotalCustomers,
    int ActivePolicies,
    int TotalClaims,
    int PendingClaims,
    int ApprovedClaims,
    int RejectedClaims,
    int PendingDocuments,
    decimal TotalClaimedAmount,
    decimal TotalApprovedAmount,
    double AverageProcessingHours,
    IReadOnlyList<ChartSeriesPointDto> ClaimsByStatus,
    IReadOnlyList<ChartSeriesPointDto> ClaimsByCategory,
    IReadOnlyList<MonthlyTrendPointDto> MonthlyTrends,
    IReadOnlyList<EmployeeWorkloadDto> TopEmployeeWorkloads);

public sealed record DashboardQueueItemDto(
    int Id,
    string ReferenceNumber,
    string Title,
    string Status,
    string Priority,
    DateTime DateUtc);

public sealed record EmployeeActivityDto(
    long Id,
    string Action,
    string EntityType,
    string EntityId,
    DateTime OccurredAt);

public sealed record EmployeeDashboardDto(
    int AssignedClaimsCount,
    int OpenCasesCount,
    int OverdueCasesCount,
    int DocumentsAwaitingVerificationCount,
    int OpenSupportTicketsCount,
    IReadOnlyList<DashboardQueueItemDto> AssignedClaims,
    IReadOnlyList<DashboardQueueItemDto> AttentionCases,
    IReadOnlyList<DashboardQueueItemDto> PendingDocuments,
    IReadOnlyList<EmployeeActivityDto> RecentActivities);

public static class ReportTypes
{
    public const string ClaimsSummary = "claims-summary";
    public const string PendingClaims = "pending-claims";
    public const string ApprovalDecisions = "approval-decisions";
    public const string DocumentVerification = "document-verification";
    public const string EmployeeWorkload = "employee-workload";
    public const string ProcessingTime = "processing-time";
    public const string CustomerPolicies = "customer-policies";
    public const string OperationalPerformance = "operational-performance";

    public static readonly IReadOnlyList<(string Key, string Title, string Description)> Catalog =
    [
        (ClaimsSummary, "Claims Summary Report", "All registered claims with customer, policy category, claimed/approved amounts, and status."),
        (PendingClaims, "Pending Claims Report", "Open non-terminal claims awaiting document verification, review, or approval."),
        (ApprovalDecisions, "Approved & Rejected Claims Report", "Formal managerial and financial analyst decisions with payout amounts and reasons."),
        (DocumentVerification, "Document Verification Report", "Uploaded verification documents, categories, statuses, checklist results, and verifiers."),
        (EmployeeWorkload, "Employee Workload Report", "Active claims, open/escalated/overdue cases, and open support tickets per employee."),
        (ProcessingTime, "Claim Processing Time Report", "Submitted vs. decided/closed claims with cycle duration in hours."),
        (CustomerPolicies, "Customer & Policy Report", "Policyholders and active/inactive policies with decimal coverage, premium, and claim counts."),
        (OperationalPerformance, "Operational Performance Report", "Aggregated claim volume, approval rates, and payout totals grouped by policy category.")
    ];
}

public sealed record ReportQueryFilter(
    DateTime? FromUtc,
    DateTime? ToUtc,
    string? Status,
    string? Search,
    int Page = 1,
    int PageSize = 15);

public sealed record ReportPageDto(
    string ReportKey,
    string Title,
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    int TotalCount,
    int Page,
    int PageSize)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public sealed record ReportExportResult(
    byte[] Content,
    string ContentType,
    string FileName);

public interface IDashboardService
{
    Task<ManagementDashboardDto> GetManagementDashboardAsync(CancellationToken ct = default);
    Task<EmployeeDashboardDto> GetEmployeeDashboardAsync(int userId, CancellationToken ct = default);
}

public interface IReportingService
{
    Task<ReportPageDto> GenerateReportAsync(string reportKey, ReportQueryFilter filter, CancellationToken ct = default);
    Task<ReportExportResult> ExportReportAsync(
        string reportKey,
        ReportQueryFilter filter,
        string format,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);
}
