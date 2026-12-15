using System.Text;
using ClaimBridge.Application.Reporting;
using ClaimBridge.Infrastructure.Reporting;

namespace ClaimBridge.UnitTests.Reporting;

public sealed class ReportingExportTests
{
    [Fact]
    public void ReportCatalog_ShouldContainAllEightMisReports()
    {
        Assert.Equal(8, ReportTypes.Catalog.Count);
        var keys = ReportTypes.Catalog.Select(c => c.Key).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(ReportTypes.ClaimsSummary, keys);
        Assert.Contains(ReportTypes.PendingClaims, keys);
        Assert.Contains(ReportTypes.ApprovalDecisions, keys);
        Assert.Contains(ReportTypes.DocumentVerification, keys);
        Assert.Contains(ReportTypes.EmployeeWorkload, keys);
        Assert.Contains(ReportTypes.ProcessingTime, keys);
        Assert.Contains(ReportTypes.CustomerPolicies, keys);
        Assert.Contains(ReportTypes.OperationalPerformance, keys);
    }

    [Fact]
    public void BuildCsvBytes_ShouldIncludeUtf8BomEscapeQuotesAndNeutralizeFormulaInjection()
    {
        var columns = new[] { "Reference", "Claimant", "FormulaCheck", "PositiveCheck", "MinusCheck", "AtCheck" };
        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "CLM-2026-0001", "Asha \"VIP\", Verma", "=SUM(A1:A2)", "+1+1", "-2+3", "@cmd" }
        };

        var bytes = ReportingService.BuildCsvBytes(columns, rows);

        // UTF-8 BOM
        Assert.True(bytes.Length >= 3);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);

        var text = Encoding.UTF8.GetString(bytes.AsSpan(3));
        Assert.Contains("\"Reference\",\"Claimant\",\"FormulaCheck\",\"PositiveCheck\",\"MinusCheck\",\"AtCheck\"", text);
        Assert.Contains("\"CLM-2026-0001\",\"Asha \"\"VIP\"\", Verma\",\"'=SUM(A1:A2)\",\"'+1+1\",\"'-2+3\",\"'@cmd\"", text);
    }
}
