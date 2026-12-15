using System.Globalization;
using System.Text;
using System.Text.Json;
using ClaimBridge.Application.Cases;
using ClaimBridge.Application.Reporting;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Reporting;

public sealed class ReportingService : IReportingService
{
    private readonly ClaimBridgeDbContext _dbContext;
    private readonly ICaseService _caseService;

    public ReportingService(ClaimBridgeDbContext dbContext, ICaseService caseService)
    {
        _dbContext = dbContext;
        _caseService = caseService;
    }

    public async Task<ReportPageDto> GenerateReportAsync(
        string reportKey,
        ReportQueryFilter filter,
        CancellationToken ct = default)
    {
        var (title, columns, allRows) = await BuildReportDatasetAsync(reportKey, filter, ct);

        var safePage = Math.Max(1, filter.Page);
        var safePageSize = Math.Clamp(filter.PageSize, 1, 100);
        var pagedRows = allRows
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToList();

        return new ReportPageDto(reportKey, title, columns, pagedRows, allRows.Count, safePage, safePageSize);
    }

    public async Task<ReportExportResult> ExportReportAsync(
        string reportKey,
        ReportQueryFilter filter,
        string format,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var (title, columns, allRows) = await BuildReportDatasetAsync(reportKey, filter, ct);
        var normalizedFormat = format.Trim().ToLowerInvariant();
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);

        byte[] bytes;
        string contentType;
        string extension;

        switch (normalizedFormat)
        {
            case "csv":
                bytes = BuildCsvBytes(columns, allRows);
                contentType = "text/csv; charset=utf-8";
                extension = "csv";
                break;
            case "xlsx":
            case "excel":
                bytes = BuildExcelBytes(title, columns, allRows);
                contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                extension = "xlsx";
                break;
            default:
                throw new BusinessRuleException("Unsupported export format. Allowed formats: csv, xlsx.", "unsupported_export_format");
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "ReportExported",
            EntityType = "MisReport",
            EntityId = reportKey,
            NewValuesJson = JsonSerializer.Serialize(new
            {
                Format = extension,
                RowCount = allRows.Count,
                filter.Status,
                filter.FromUtc,
                filter.ToUtc
            }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync(ct);

        return new ReportExportResult(bytes, contentType, $"claimbridge-{reportKey}-{stamp}.{extension}");
    }

    private async Task<(string Title, IReadOnlyList<string> Columns, List<IReadOnlyList<string>> Rows)> BuildReportDatasetAsync(
        string reportKey,
        ReportQueryFilter filter,
        CancellationToken ct)
    {
        return reportKey switch
        {
            ReportTypes.ClaimsSummary => await BuildClaimsSummaryAsync(filter, pendingOnly: false, ct),
            ReportTypes.PendingClaims => await BuildClaimsSummaryAsync(filter, pendingOnly: true, ct),
            ReportTypes.ApprovalDecisions => await BuildApprovalDecisionsAsync(filter, ct),
            ReportTypes.DocumentVerification => await BuildDocumentVerificationAsync(filter, ct),
            ReportTypes.EmployeeWorkload => await BuildEmployeeWorkloadAsync(filter, ct),
            ReportTypes.ProcessingTime => await BuildProcessingTimeAsync(filter, ct),
            ReportTypes.CustomerPolicies => await BuildCustomerPoliciesAsync(filter, ct),
            ReportTypes.OperationalPerformance => await BuildOperationalPerformanceAsync(filter, ct),
            _ => throw new NotFoundException($"Report '{reportKey}' does not exist.", "report_not_found")
        };
    }

    private async Task<(string, IReadOnlyList<string>, List<IReadOnlyList<string>>)> BuildClaimsSummaryAsync(
        ReportQueryFilter filter,
        bool pendingOnly,
        CancellationToken ct)
    {
        var query = _dbContext.Claims
            .AsNoTracking()
            .Include(c => c.Customer)
            .Include(c => c.Policy)
            .AsQueryable();

        if (pendingOnly)
        {
            query = query.Where(c =>
                c.Status != ClaimStatus.Approved &&
                c.Status != ClaimStatus.Rejected &&
                c.Status != ClaimStatus.Closed);
        }

        if (filter.FromUtc.HasValue) query = query.Where(c => c.CreatedAt >= filter.FromUtc.Value);
        if (filter.ToUtc.HasValue) query = query.Where(c => c.CreatedAt <= filter.ToUtc.Value);

        if (!string.IsNullOrWhiteSpace(filter.Status) && Enum.TryParse<ClaimStatus>(filter.Status, true, out var parsedStatus))
        {
            query = query.Where(c => c.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(c =>
                c.ClaimNumber.Contains(term) ||
                c.Title.Contains(term) ||
                c.Customer.FullName.Contains(term) ||
                c.Policy.PolicyNumber.Contains(term));
        }

        var items = await query.OrderByDescending(c => c.CreatedAt).ToListAsync(ct);

        var columns = new[]
        {
            "Claim Number", "Customer", "Policy Number", "Category",
            "Title", "Priority", "Status", "Claimed (INR)", "Approved (INR)", "Created (UTC)"
        };

        var rows = items.Select(c => (IReadOnlyList<string>)
        [
            c.ClaimNumber,
            c.Customer.FullName,
            c.Policy.PolicyNumber,
            c.Policy.Category.ToString(),
            c.Title,
            c.Priority.ToString(),
            c.Status.ToString(),
            c.ClaimedAmount.ToString("F2", CultureInfo.InvariantCulture),
            c.ApprovedAmount?.ToString("F2", CultureInfo.InvariantCulture) ?? "0.00",
            c.CreatedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
        ]).ToList();

        return (pendingOnly ? "Pending Claims Report" : "Claims Summary Report", columns, rows);
    }

    private async Task<(string, IReadOnlyList<string>, List<IReadOnlyList<string>>)> BuildApprovalDecisionsAsync(
        ReportQueryFilter filter,
        CancellationToken ct)
    {
        var query = _dbContext.ClaimApprovals
            .AsNoTracking()
            .Include(a => a.Claim)
                .ThenInclude(c => c.Customer)
            .AsQueryable();

        if (filter.FromUtc.HasValue) query = query.Where(a => a.DecidedAt >= filter.FromUtc.Value);
        if (filter.ToUtc.HasValue) query = query.Where(a => a.DecidedAt <= filter.ToUtc.Value);

        if (!string.IsNullOrWhiteSpace(filter.Status) && Enum.TryParse<ApprovalDecision>(filter.Status, true, out var parsedDecision))
        {
            query = query.Where(a => a.Decision == parsedDecision);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(a =>
                a.Claim.ClaimNumber.Contains(term) ||
                a.Claim.Customer.FullName.Contains(term) ||
                a.MandatoryReason.Contains(term));
        }

        var items = await query.OrderByDescending(a => a.DecidedAt).ToListAsync(ct);
        var reviewerIds = items.Select(i => i.ReviewerUserId).Distinct().ToList();
        var reviewerNames = reviewerIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users.AsNoTracking()
                .Where(u => reviewerIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var columns = new[]
        {
            "Claim Number", "Customer", "Reviewer", "Decision",
            "Claimed (INR)", "Approved (INR)", "Reason", "Decided (UTC)"
        };

        var rows = items.Select(a => (IReadOnlyList<string>)
        [
            a.Claim.ClaimNumber,
            a.Claim.Customer.FullName,
            reviewerNames.GetValueOrDefault(a.ReviewerUserId, $"User #{a.ReviewerUserId}"),
            a.Decision.ToString(),
            a.Claim.ClaimedAmount.ToString("F2", CultureInfo.InvariantCulture),
            a.DecisionAmount?.ToString("F2", CultureInfo.InvariantCulture) ?? "0.00",
            a.MandatoryReason,
            a.DecidedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
        ]).ToList();

        return ("Approved & Rejected Claims Report", columns, rows);
    }

    private async Task<(string, IReadOnlyList<string>, List<IReadOnlyList<string>>)> BuildDocumentVerificationAsync(
        ReportQueryFilter filter,
        CancellationToken ct)
    {
        var query = _dbContext.ClaimDocuments
            .AsNoTracking()
            .Include(d => d.Customer)
            .Include(d => d.Claim)
            .Include(d => d.ChecklistItems)
            .AsQueryable();

        if (filter.FromUtc.HasValue) query = query.Where(d => d.UploadedAt >= filter.FromUtc.Value);
        if (filter.ToUtc.HasValue) query = query.Where(d => d.UploadedAt <= filter.ToUtc.Value);

        if (!string.IsNullOrWhiteSpace(filter.Status) && Enum.TryParse<DocumentStatus>(filter.Status, true, out var parsedStatus))
        {
            query = query.Where(d => d.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(d =>
                d.OriginalFileName.Contains(term) ||
                d.Customer.FullName.Contains(term) ||
                (d.Claim != null && d.Claim.ClaimNumber.Contains(term)));
        }

        var docs = await query.OrderByDescending(d => d.UploadedAt).ToListAsync(ct);

        var columns = new[]
        {
            "Document", "Category", "Customer", "Claim Number",
            "Version", "Status", "Checks Passed", "Uploaded (UTC)"
        };

        var rows = docs.Select(d => (IReadOnlyList<string>)
        [
            d.OriginalFileName,
            d.Category.ToString(),
            d.Customer.FullName,
            d.Claim?.ClaimNumber ?? "KYC/General",
            $"v{d.Version}",
            d.Status.ToString(),
            $"{d.ChecklistItems.Count(i => i.IsPassed)}/{d.ChecklistItems.Count}",
            d.UploadedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
        ]).ToList();

        return ("Document Verification Report", columns, rows);
    }

    private async Task<(string, IReadOnlyList<string>, List<IReadOnlyList<string>>)> BuildEmployeeWorkloadAsync(
        ReportQueryFilter filter,
        CancellationToken ct)
    {
        var workloads = await _caseService.GetWorkloadAsync(ct);

        var openTicketsByUser = await _dbContext.SupportTickets
            .AsNoTracking()
            .Where(t =>
                t.AssignedToUserId != null &&
                t.Status != TicketStatus.Resolved &&
                t.Status != TicketStatus.Closed)
            .GroupBy(t => t.AssignedToUserId!.Value)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);

        IEnumerable<EmployeeWorkloadDto> filtered = workloads;
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            filtered = filtered.Where(w =>
                w.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                w.EmployeeCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                w.JobTitle.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var columns = new[]
        {
            "Employee Code", "Employee Name", "Job Title",
            "Active Claims", "Open Cases", "Escalated Cases", "Overdue Cases", "Open Support Tickets"
        };

        var rows = filtered.Select(w => (IReadOnlyList<string>)
        [
            w.EmployeeCode,
            w.FullName,
            w.JobTitle,
            w.ActiveClaims.ToString(CultureInfo.InvariantCulture),
            w.OpenCases.ToString(CultureInfo.InvariantCulture),
            w.EscalatedCases.ToString(CultureInfo.InvariantCulture),
            w.OverdueCases.ToString(CultureInfo.InvariantCulture),
            openTicketsByUser.GetValueOrDefault(w.UserId, 0).ToString(CultureInfo.InvariantCulture)
        ]).ToList();

        return ("Employee Workload Report", columns, rows);
    }

    private async Task<(string, IReadOnlyList<string>, List<IReadOnlyList<string>>)> BuildProcessingTimeAsync(
        ReportQueryFilter filter,
        CancellationToken ct)
    {
        var query = _dbContext.Claims
            .AsNoTracking()
            .Include(c => c.Customer)
            .Include(c => c.Policy)
            .Where(c => c.SubmittedAt != null);

        if (filter.FromUtc.HasValue) query = query.Where(c => c.SubmittedAt >= filter.FromUtc.Value);
        if (filter.ToUtc.HasValue) query = query.Where(c => c.SubmittedAt <= filter.ToUtc.Value);

        if (!string.IsNullOrWhiteSpace(filter.Status) && Enum.TryParse<ClaimStatus>(filter.Status, true, out var parsedStatus))
        {
            query = query.Where(c => c.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(c => c.ClaimNumber.Contains(term) || c.Customer.FullName.Contains(term));
        }

        var claims = await query.OrderByDescending(c => c.SubmittedAt).ToListAsync(ct);
        var now = DateTime.UtcNow;

        var columns = new[]
        {
            "Claim Number", "Category", "Customer", "Current Status",
            "Submitted (UTC)", "Completed (UTC)", "Elapsed Hours"
        };

        var rows = claims.Select(c =>
        {
            var isTerminal = c.Status is ClaimStatus.Approved or ClaimStatus.Rejected or ClaimStatus.Closed;
            var end = isTerminal ? (c.ClosedAt ?? c.UpdatedAt) : now;
            var hours = Math.Max(0, (end - c.SubmittedAt!.Value).TotalHours);
            return (IReadOnlyList<string>)
            [
                c.ClaimNumber,
                c.Policy.Category.ToString(),
                c.Customer.FullName,
                c.Status.ToString(),
                c.SubmittedAt.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                isTerminal ? end.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "In Progress",
                hours.ToString("F1", CultureInfo.InvariantCulture)
            ];
        }).ToList();

        return ("Claim Processing Time Report", columns, rows);
    }

    private async Task<(string, IReadOnlyList<string>, List<IReadOnlyList<string>>)> BuildCustomerPoliciesAsync(
        ReportQueryFilter filter,
        CancellationToken ct)
    {
        var query = _dbContext.InsurancePolicies
            .AsNoTracking()
            .Include(p => p.Customer)
            .Include(p => p.Claims)
            .AsQueryable();

        if (filter.FromUtc.HasValue) query = query.Where(p => p.CreatedAt >= filter.FromUtc.Value);
        if (filter.ToUtc.HasValue) query = query.Where(p => p.CreatedAt <= filter.ToUtc.Value);

        if (!string.IsNullOrWhiteSpace(filter.Status) && Enum.TryParse<PolicyStatus>(filter.Status, true, out var parsedStatus))
        {
            query = query.Where(p => p.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(p =>
                p.PolicyNumber.Contains(term) ||
                p.Customer.FullName.Contains(term) ||
                p.Customer.CustomerCode.Contains(term));
        }

        var policies = await query.OrderByDescending(p => p.CreatedAt).ToListAsync(ct);

        var columns = new[]
        {
            "Policy Number", "Customer Code", "Customer Name", "KYC Status",
            "Category", "Plan", "Coverage (INR)", "Premium (INR)", "Policy Status", "Claims Filed"
        };

        var rows = policies.Select(p => (IReadOnlyList<string>)
        [
            p.PolicyNumber,
            p.Customer.CustomerCode,
            p.Customer.FullName,
            p.Customer.KycStatus.ToString(),
            p.Category.ToString(),
            p.PlanName,
            p.CoverageAmount.ToString("F2", CultureInfo.InvariantCulture),
            p.PremiumAmount.ToString("F2", CultureInfo.InvariantCulture),
            p.Status.ToString(),
            p.Claims.Count.ToString(CultureInfo.InvariantCulture)
        ]).ToList();

        return ("Customer & Policy Report", columns, rows);
    }

    private async Task<(string, IReadOnlyList<string>, List<IReadOnlyList<string>>)> BuildOperationalPerformanceAsync(
        ReportQueryFilter filter,
        CancellationToken ct)
    {
        var query = _dbContext.Claims
            .AsNoTracking()
            .Include(c => c.Policy)
            .AsQueryable();

        if (filter.FromUtc.HasValue) query = query.Where(c => c.CreatedAt >= filter.FromUtc.Value);
        if (filter.ToUtc.HasValue) query = query.Where(c => c.CreatedAt <= filter.ToUtc.Value);

        var claims = await query.ToListAsync(ct);

        var grouped = claims
            .GroupBy(c => c.Policy.Category)
            .OrderBy(g => g.Key.ToString())
            .Select(g =>
            {
                var total = g.Count();
                var approved = g.Count(x => x.Status == ClaimStatus.Approved || (x.Status == ClaimStatus.Closed && x.ApprovedAmount != null));
                var rejected = g.Count(x => x.Status == ClaimStatus.Rejected);
                var decided = approved + rejected;
                var approvalRate = decided == 0 ? 0m : Math.Round(approved * 100m / decided, 1);

                return (IReadOnlyList<string>)
                [
                    g.Key.ToString(),
                    total.ToString(CultureInfo.InvariantCulture),
                    approved.ToString(CultureInfo.InvariantCulture),
                    rejected.ToString(CultureInfo.InvariantCulture),
                    $"{approvalRate.ToString("F1", CultureInfo.InvariantCulture)}%",
                    g.Sum(x => x.ClaimedAmount).ToString("F2", CultureInfo.InvariantCulture),
                    g.Where(x => x.ApprovedAmount.HasValue).Sum(x => x.ApprovedAmount!.Value).ToString("F2", CultureInfo.InvariantCulture)
                ];
            })
            .ToList();

        var columns = new[]
        {
            "Policy Category", "Total Claims", "Approved", "Rejected",
            "Approval Rate", "Total Claimed (INR)", "Total Approved (INR)"
        };

        return ("Operational Performance Report", columns, grouped);
    }

    public static byte[] BuildCsvBytes(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", columns.Select(EscapeCsvCell)));

        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(",", row.Select(EscapeCsvCell)));
        }

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static string EscapeCsvCell(string? value)
    {
        var raw = value ?? string.Empty;
        // Mitigate spreadsheet CSV formula injection (=, +, -, @, tab, CR)
        if (raw.Length > 0 && (raw[0] == '=' || raw[0] == '+' || raw[0] == '-' || raw[0] == '@' || raw[0] == '\t' || raw[0] == '\r'))
        {
            raw = "'" + raw;
        }
        return $"\"{raw.Replace("\"", "\"\"")}\"";
    }

    private static byte[] BuildExcelBytes(
        string title,
        IReadOnlyList<string> columns,
        IReadOnlyList<IReadOnlyList<string>> rows)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add(title.Length > 31 ? title[..31] : title);

        for (var col = 0; col < columns.Count; col++)
        {
            var cell = worksheet.Cell(1, col + 1);
            cell.Value = columns[col];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F2942");
            cell.Style.Font.FontColor = XLColor.White;
        }

        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            for (var c = 0; c < row.Count; c++)
            {
                var cell = worksheet.Cell(r + 2, c + 1);
                var val = row[c];
                if (decimal.TryParse(val, NumberStyles.Number, CultureInfo.InvariantCulture, out var numVal) &&
                    !val.StartsWith("0", StringComparison.Ordinal))
                {
                    cell.Value = numVal;
                }
                else
                {
                    cell.Value = val;
                }
            }
        }

        worksheet.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }
}
