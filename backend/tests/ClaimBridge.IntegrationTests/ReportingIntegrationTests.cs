using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimBridge.Application.Auth;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Customers;
using ClaimBridge.Application.Policies;
using ClaimBridge.Application.Reporting;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace ClaimBridge.IntegrationTests;

public sealed class ReportingIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string TestJwtSecret = "IntegrationTest_Reports_Secret_Key_32_Bytes_Long_444";
    private const string TestDemoPassword = "ClaimBridge!TestPassword2026";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _testConnectionString;

    public ReportingIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _testConnectionString = TestEnvHelper.GetDefaultConnectionString().Replace(
            "Database=ClaimBridgeDb;",
            "Database=ClaimBridgeDb_ReportsTest;",
            StringComparison.OrdinalIgnoreCase);

        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = _testConnectionString,
                    ["Jwt:Secret"] = TestJwtSecret,
                    ["Jwt:Issuer"] = "ClaimBridge.Api",
                    ["Jwt:Audience"] = "ClaimBridge.Client",
                    ["Seed:Enabled"] = "true",
                    ["Seed:DemoPassword"] = TestDemoPassword,
                    ["RateLimiting:AuthPermitLimit"] = "200"
                });
            });
        });
    }

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ClaimBridgeDbContext>()
            .UseSqlServer(_testConnectionString)
            .Options;

        await using var db = new ClaimBridgeDbContext(options);
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<HttpClient> LoginAsAsync(string email)
    {
        var client = _factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, TestDemoPassword));
        res.EnsureSuccessStatusCode();
        var auth = await res.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private sealed record CatalogDto(string Key, string Title, string Description);

    [Fact]
    public async Task DashboardsAndReports_ShouldEnforceRbacReturnRealMetricsAndExportCsvAndExcel()
    {
        using var adminClient = await LoginAsAsync("admin@abcassurance.local");
        using var managerClient = await LoginAsAsync("manager@abcassurance.local");
        using var claimsClient = await LoginAsAsync("claims@abcassurance.local");

        // Setup real operational records (Customer + Active Policy + Submitted Claim)
        var custRes = await adminClient.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            "Vikram Malhotra", $"vikram.{Guid.NewGuid():N}@example.com", "+91-9811122233",
            null, "Mumbai", "Maharashtra", "400001"));
        Assert.Equal(HttpStatusCode.Created, custRes.StatusCode);
        var customer = await custRes.Content.ReadFromJsonAsync<CustomerDetailDto>(JsonOptions);
        Assert.NotNull(customer);

        var startDate = DateTime.UtcNow.Date.AddDays(-15);
        var polRes = await adminClient.PostAsJsonAsync("/api/policies", new CreatePolicyRequest(
            customer.Id, PolicyCategory.Motor, "Comprehensive Motor Protect", 300000.00m, 12500.00m,
            startDate, startDate.AddYears(1)));
        Assert.Equal(HttpStatusCode.Created, polRes.StatusCode);
        var policy = await polRes.Content.ReadFromJsonAsync<PolicyDetailDto>(JsonOptions);
        Assert.NotNull(policy);

        var claimRes = await claimsClient.PostAsJsonAsync("/api/claims", new CreateClaimRequest(
            customer.Id, policy.Id, "Front Bumper Collision", "Highway bumper repair",
            DateTime.UtcNow.Date.AddDays(-1), 28500.00m, ClaimPriority.High, SubmitImmediately: true));
        Assert.Equal(HttpStatusCode.Created, claimRes.StatusCode);
        var claim = await claimRes.Content.ReadFromJsonAsync<ClaimDetailDto>(JsonOptions);
        Assert.NotNull(claim);

        // 1. ClaimsExecutive cannot access management dashboard or MIS reports (403)
        var forbiddenMgmt = await claimsClient.GetAsync("/api/dashboard/management");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenMgmt.StatusCode);

        var forbiddenCatalog = await claimsClient.GetAsync("/api/reports/catalog");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCatalog.StatusCode);

        var forbiddenReport = await claimsClient.GetAsync("/api/reports/claims-summary");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenReport.StatusCode);

        var forbiddenExport = await claimsClient.GetAsync("/api/reports/claims-summary/export?format=csv");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenExport.StatusCode);

        // 2. ClaimsExecutive can access personal Employee Dashboard (200)
        var employeeDash = await claimsClient.GetFromJsonAsync<EmployeeDashboardDto>("/api/dashboard/employee", JsonOptions);
        Assert.NotNull(employeeDash);
        Assert.True(employeeDash.AssignedClaimsCount >= 0);
        Assert.NotNull(employeeDash.AssignedClaims);
        Assert.NotNull(employeeDash.RecentActivities);

        // 3. OperationsManager receives live SQL-backed Management Dashboard KPIs
        var mgmtDash = await managerClient.GetFromJsonAsync<ManagementDashboardDto>("/api/dashboard/management", JsonOptions);
        Assert.NotNull(mgmtDash);
        Assert.True(mgmtDash.TotalCustomers > 0);
        Assert.True(mgmtDash.ActivePolicies > 0);
        Assert.True(mgmtDash.TotalClaims > 0);
        Assert.NotEmpty(mgmtDash.ClaimsByStatus);
        Assert.NotEmpty(mgmtDash.ClaimsByCategory);
        Assert.NotEmpty(mgmtDash.MonthlyTrends);

        // 4. Report Catalog contains all 8 reports and each executes against SQL Server
        var catalog = await managerClient.GetFromJsonAsync<List<CatalogDto>>("/api/reports/catalog", JsonOptions);
        Assert.NotNull(catalog);
        Assert.Equal(8, catalog.Count);

        foreach (var item in catalog)
        {
            var report = await managerClient.GetFromJsonAsync<ReportPageDto>(
                $"/api/reports/{item.Key}?page=1&pageSize=10",
                JsonOptions);
            Assert.NotNull(report);
            Assert.Equal(item.Key, report.ReportKey);
            Assert.NotEmpty(report.Columns);
        }

        // 5. Filtering & CSV / Excel exports work and write audit logs
        var csvRes = await managerClient.GetAsync($"/api/reports/claims-summary/export?format=csv&search={claim.ClaimNumber}");
        Assert.Equal(HttpStatusCode.OK, csvRes.StatusCode);
        Assert.StartsWith("text/csv", csvRes.Content.Headers.ContentType?.MediaType, StringComparison.OrdinalIgnoreCase);
        var csvBytes = await csvRes.Content.ReadAsByteArrayAsync();
        var csvText = Encoding.UTF8.GetString(csvBytes);
        Assert.Contains("Claim Number", csvText);
        Assert.Contains(claim.ClaimNumber, csvText);

        var xlsxRes = await managerClient.GetAsync("/api/reports/claims-summary/export?format=xlsx");
        Assert.Equal(HttpStatusCode.OK, xlsxRes.StatusCode);
        Assert.Equal(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            xlsxRes.Content.Headers.ContentType?.MediaType);
        var xlsxBytes = await xlsxRes.Content.ReadAsByteArrayAsync();
        Assert.True(xlsxBytes.Length > 100);
        // .xlsx files are ZIP archives starting with "PK"
        Assert.Equal((byte)'P', xlsxBytes[0]);
        Assert.Equal((byte)'K', xlsxBytes[1]);

        var badFormatRes = await managerClient.GetAsync("/api/reports/claims-summary/export?format=pdf");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badFormatRes.StatusCode);

        // Verify ReportExported audit records were persisted
        var options = new DbContextOptionsBuilder<ClaimBridgeDbContext>()
            .UseSqlServer(_testConnectionString)
            .Options;
        await using var db = new ClaimBridgeDbContext(options);
        var exportLogs = await db.AuditLogs
            .Where(a => a.Action == "ReportExported" && a.EntityType == "MisReport" && a.EntityId == "claims-summary")
            .ToListAsync();
        Assert.True(exportLogs.Count >= 2);
    }
}
