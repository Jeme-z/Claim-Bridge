using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimBridge.Application.Approvals;
using ClaimBridge.Application.Auth;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Application.Customers;
using ClaimBridge.Application.Policies;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimBridge.IntegrationTests;

public sealed class ApprovalsIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string TestJwtSecret = "IntegrationTest_Approvals_Secret_Key_32_Bytes_Long_111";
    private const string TestDemoPassword = "ClaimBridge!TestPassword2026";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _testConnectionString;

    public ApprovalsIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _testConnectionString = TestEnvHelper.GetDefaultConnectionString().Replace(
            "Database=ClaimBridgeDb;",
            "Database=ClaimBridgeDb_ApprovalsTest;",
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
    public async Task ApprovalWorkflow_ShouldEnforceRbacMandatoryReasonsAmountsAndHistory()
    {
        using var adminClient = await LoginAsAsync("admin@abcassurance.local");
        using var claimsClient = await LoginAsAsync("claims@abcassurance.local");
        using var managerClient = await LoginAsAsync("manager@abcassurance.local");
        using var financeClient = await LoginAsAsync("finance@abcassurance.local");

        // Setup customer, policy, and claim progressed to ApprovalPending
        var custRes = await adminClient.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            "Deepak Kulkarni", $"deepak.{Guid.NewGuid():N}@example.com", "+91-9822011223",
            null, "Nagpur", "Maharashtra", "440001"));
        var customer = await custRes.Content.ReadFromJsonAsync<CustomerDetailDto>(JsonOptions);
        Assert.NotNull(customer);

        var startDate = DateTime.UtcNow.Date.AddDays(-15);
        var polRes = await adminClient.PostAsJsonAsync("/api/policies", new CreatePolicyRequest(
            customer.Id, PolicyCategory.Motor, "Motor Elite", 400000m, 11000m,
            startDate, startDate.AddYears(1)));
        var policy = await polRes.Content.ReadFromJsonAsync<PolicyDetailDto>(JsonOptions);
        Assert.NotNull(policy);

        var clmRes = await claimsClient.PostAsJsonAsync("/api/claims", new CreateClaimRequest(
            customer.Id, policy.Id, "Rear Axle Collision Repair", "Rear axle & bumper replacement",
            DateTime.UtcNow.Date.AddDays(-3), 50000.00m, ClaimPriority.High, SubmitImmediately: true));
        var claim = await clmRes.Content.ReadFromJsonAsync<ClaimDetailDto>(JsonOptions);
        Assert.NotNull(claim);

        foreach (var next in new[] { ClaimStatus.UnderReview, ClaimStatus.VerificationPending, ClaimStatus.ApprovalPending })
        {
            var tRes = await claimsClient.PostAsJsonAsync($"/api/claims/{claim.Id}/transition",
                new TransitionClaimStatusRequest(next, $"Progressed to {next}", claim.RowVersion));
            tRes.EnsureSuccessStatusCode();
            claim = await tRes.Content.ReadFromJsonAsync<ClaimDetailDto>(JsonOptions);
            Assert.NotNull(claim);
        }

        // ClaimsExecutive lacks ClaimsApprove -> 403 Forbidden
        var forbiddenQueue = await claimsClient.GetAsync("/api/approvals/pending");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenQueue.StatusCode);

        var forbiddenDecide = await claimsClient.PostAsJsonAsync($"/api/approvals/{claim.Id}/decide",
            new SubmitApprovalDecisionRequest(ApprovalDecision.Approved, 50000m, "Self-approve attempt", claim.RowVersion));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDecide.StatusCode);

        // OperationsManager views pending queue & eligible reviewers
        var pendingPage = await managerClient.GetFromJsonAsync<PagedResult<PendingApprovalClaimDto>>(
            "/api/approvals/pending", JsonOptions);
        Assert.NotNull(pendingPage);
        var pendingItem = pendingPage.Items.First(i => i.ClaimId == claim.Id);

        var reviewers = await managerClient.GetFromJsonAsync<List<AssigneeOptionDto>>(
            "/api/approvals/reviewers", JsonOptions);
        Assert.NotNull(reviewers);
        var analyst = reviewers.First(r => r.JobTitle == "Financial Operations Analyst");

        // Assigning non-approver (ClaimsExecutive) must fail (422)
        var nonApprovers = await claimsClient.GetFromJsonAsync<List<AssigneeOptionDto>>("/api/claims/assignees", JsonOptions);
        var claimsExec = nonApprovers!.First(a => a.JobTitle == "Insurance Claims Executive");
        var badAssign = await managerClient.PatchAsJsonAsync($"/api/approvals/{claim.Id}/assign-reviewer",
            new AssignApprovalReviewerRequest(claimsExec.Id, pendingItem.RowVersion));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badAssign.StatusCode);

        // Assign FinancialAnalyst as reviewer
        var assignRes = await managerClient.PatchAsJsonAsync($"/api/approvals/{claim.Id}/assign-reviewer",
            new AssignApprovalReviewerRequest(analyst.Id, pendingItem.RowVersion));
        Assert.Equal(HttpStatusCode.OK, assignRes.StatusCode);
        var assignedItem = await assignRes.Content.ReadFromJsonAsync<PendingApprovalClaimDto>(JsonOptions);
        Assert.NotNull(assignedItem);

        // Cannot approve more than ClaimedAmount (422)
        var overApprove = await financeClient.PostAsJsonAsync($"/api/approvals/{claim.Id}/decide",
            new SubmitApprovalDecisionRequest(ApprovalDecision.Approved, 65000m, "Over claimed amount", assignedItem.RowVersion));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, overApprove.StatusCode);

        // Return for review -> UnderReview
        var returnRes = await financeClient.PostAsJsonAsync($"/api/approvals/{claim.Id}/decide",
            new SubmitApprovalDecisionRequest(ApprovalDecision.ReturnedForReview, null, "Need garage invoice stamp", assignedItem.RowVersion));
        Assert.Equal(HttpStatusCode.OK, returnRes.StatusCode);

        // ClaimsExecutive moves back to VerificationPending -> ApprovalPending
        claim = await claimsClient.GetFromJsonAsync<ClaimDetailDto>($"/api/claims/{claim.Id}", JsonOptions);
        Assert.Equal(ClaimStatus.UnderReview, claim!.Status);
        foreach (var next in new[] { ClaimStatus.VerificationPending, ClaimStatus.ApprovalPending })
        {
            var tRes = await claimsClient.PostAsJsonAsync($"/api/claims/{claim!.Id}/transition",
                new TransitionClaimStatusRequest(next, "Updated invoice attached", claim.RowVersion));
            claim = await tRes.Content.ReadFromJsonAsync<ClaimDetailDto>(JsonOptions);
        }

        // Stale RowVersion from earlier must return 409 Conflict
        var staleDecide = await financeClient.PostAsJsonAsync($"/api/approvals/{claim!.Id}/decide",
            new SubmitApprovalDecisionRequest(ApprovalDecision.Approved, 40000m, "Stale version check", assignedItem.RowVersion));
        Assert.Equal(HttpStatusCode.Conflict, staleDecide.StatusCode);

        // FinancialAnalyst approves partial payout (40,000.50 INR)
        var approveRes = await financeClient.PostAsJsonAsync($"/api/approvals/{claim.Id}/decide",
            new SubmitApprovalDecisionRequest(ApprovalDecision.Approved, 40000.50m, "Approved excluding depreciation", claim.RowVersion));
        Assert.Equal(HttpStatusCode.OK, approveRes.StatusCode);

        var finalClaim = await claimsClient.GetFromJsonAsync<ClaimDetailDto>($"/api/claims/{claim.Id}", JsonOptions);
        Assert.Equal(ClaimStatus.Approved, finalClaim!.Status);
        Assert.Equal(40000.50m, finalClaim.ApprovedAmount);

        var historyPage = await managerClient.GetFromJsonAsync<PagedResult<ApprovalHistoryItemDto>>(
            $"/api/approvals/history?claimId={claim.Id}", JsonOptions);
        Assert.NotNull(historyPage);
        Assert.Equal(2, historyPage.Items.Count); // ReturnedForReview + Approved

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimBridgeDbContext>();
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "ClaimApprovalDecided" && a.EntityId == claim.Id.ToString()));
    }
}
