using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimBridge.Application.Auth;
using ClaimBridge.Application.Cases;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace ClaimBridge.IntegrationTests;

public sealed class CasesIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string TestJwtSecret = "IntegrationTest_Cases_Secret_Key_32_Bytes_Long_999";
    private const string TestDemoPassword = "ClaimBridge!TestPassword2026";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _testConnectionString;

    public CasesIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _testConnectionString = TestEnvHelper.GetDefaultConnectionString().Replace(
            "Database=ClaimBridgeDb;",
            "Database=ClaimBridgeDb_CasesTest;",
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

    [Fact]
    public async Task CaseManagement_ShouldSupportAssignmentWorkloadCommentsAndEscalationRbac()
    {
        using var backOfficeClient = await LoginAsAsync("backoffice@abcassurance.local");
        using var claimsClient = await LoginAsAsync("claims@abcassurance.local");
        using var supportClient = await LoginAsAsync("support@abcassurance.local");

        // Support associate lacks CasesWrite (403)
        var forbiddenCreate = await supportClient.PostAsJsonAsync("/api/cases", new CreateCaseRequest(
            null, null, "Forbidden Case", null, "Back Office", CasePriority.Low, null, null));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);

        // Fetch assignees to get manager & backoffice IDs
        var assignees = await backOfficeClient.GetFromJsonAsync<List<ClaimBridge.Application.Claims.AssigneeOptionDto>>(
            "/api/cases/assignees", JsonOptions);
        Assert.NotNull(assignees);
        var manager = assignees.First(a => a.JobTitle == "Operations Manager");
        var backOfficeEmp = assignees.First(a => a.JobTitle == "Back Office Executive");

        // Create an overdue case assigned to BackOfficeExecutive
        var createRes = await backOfficeClient.PostAsJsonAsync("/api/cases", new CreateCaseRequest(
            null, null, "Investigate Duplicate Policy Endorsement",
            "Customer reported conflicting rider details.",
            "Policy Reconciliation", CasePriority.High, backOfficeEmp.Id,
            DateTime.UtcNow.AddDays(-2)));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var createdCase = await createRes.Content.ReadFromJsonAsync<CaseDetailDto>(JsonOptions);
        Assert.NotNull(createdCase);
        Assert.StartsWith("CASE-", createdCase.CaseNumber);
        Assert.True(createdCase.IsOverdue);

        // Overdue filter returns the case
        var overdueRes = await backOfficeClient.GetFromJsonAsync<PagedResult<CaseListItemDto>>(
            "/api/cases?overdueOnly=true", JsonOptions);
        Assert.NotNull(overdueRes);
        Assert.Contains(overdueRes.Items, c => c.Id == createdCase.Id);

        // Add internal comment (updates UpdatedAt & RowVersion)
        var commentRes = await backOfficeClient.PostAsJsonAsync($"/api/cases/{createdCase.Id}/comments",
            new AddCaseCommentRequest("Contacted underwriting desk for clarification.", IsInternal: true));
        Assert.Equal(HttpStatusCode.OK, commentRes.StatusCode);
        var commentedCase = await commentRes.Content.ReadFromJsonAsync<CaseDetailDto>(JsonOptions);
        Assert.NotNull(commentedCase);

        // ClaimsExecutive lacks CasesEscalate (403)
        var forbiddenEscalate = await claimsClient.PostAsJsonAsync($"/api/cases/{createdCase.Id}/escalate",
            new EscalateCaseRequest(manager.Id, "Unauthorized escalation", commentedCase.RowVersion));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenEscalate.StatusCode);

        // Direct status update to Escalated is blocked (422)
        var directEscalate = await backOfficeClient.PatchAsJsonAsync($"/api/cases/{createdCase.Id}/status",
            new UpdateCaseStatusRequest(CaseStatus.Escalated, "Skip escalation endpoint", commentedCase.RowVersion));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, directEscalate.StatusCode);

        // BackOfficeExecutive escalates via dedicated endpoint
        var escalateRes = await backOfficeClient.PostAsJsonAsync($"/api/cases/{createdCase.Id}/escalate",
            new EscalateCaseRequest(manager.Id, "SLA breached by 48 hours", commentedCase.RowVersion));
        Assert.Equal(HttpStatusCode.OK, escalateRes.StatusCode);
        var escalated = await escalateRes.Content.ReadFromJsonAsync<CaseDetailDto>(JsonOptions);
        Assert.NotNull(escalated);
        Assert.Equal(CaseStatus.Escalated, escalated.Status);
        Assert.Equal(manager.Id, escalated.EscalatedToUserId);
        Assert.Contains(escalated.Comments, c => c.CommentText.Contains("[ESCALATED]"));

        // Stale RowVersion triggers 409 Conflict
        var staleAssign = await backOfficeClient.PatchAsJsonAsync($"/api/cases/{createdCase.Id}/assign",
            new AssignCaseRequest(backOfficeEmp.Id, commentedCase.RowVersion));
        Assert.Equal(HttpStatusCode.Conflict, staleAssign.StatusCode);

        // Workload endpoint reflects real DB counts for manager
        var workload = await backOfficeClient.GetFromJsonAsync<List<EmployeeWorkloadDto>>(
            "/api/cases/workload", JsonOptions);
        Assert.NotNull(workload);
        var managerWorkload = workload.First(w => w.UserId == manager.Id);
        Assert.True(managerWorkload.OpenCases >= 1);
        Assert.True(managerWorkload.EscalatedCases >= 1);
        Assert.True(managerWorkload.OverdueCases >= 1);
    }
}
