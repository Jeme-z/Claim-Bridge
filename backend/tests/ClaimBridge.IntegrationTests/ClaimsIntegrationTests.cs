using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimBridge.Application.Auth;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Customers;
using ClaimBridge.Application.Policies;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimBridge.IntegrationTests;

public sealed class ClaimsIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string TestJwtSecret = "IntegrationTest_Claims_Secret_Key_32_Bytes_Long_777";
    private const string TestDemoPassword = "ClaimBridge!TestPassword2026";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _testConnectionString;

    public ClaimsIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _testConnectionString = TestEnvHelper.GetDefaultConnectionString().Replace(
            "Database=ClaimBridgeDb;",
            "Database=ClaimBridgeDb_ClaimsTest;",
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
    public async Task ClaimsLifecycle_ShouldEnforceBusinessRulesStateMachineAndRbac()
    {
        using var adminClient = await LoginAsAsync("admin@abcassurance.local");
        using var claimsClient = await LoginAsAsync("claims@abcassurance.local");
        using var managerClient = await LoginAsAsync("manager@abcassurance.local");
        using var kycClient = await LoginAsAsync("kyc@abcassurance.local");

        // Setup customer + active Health policy
        var custRes = await adminClient.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            "Sneha Iyer", $"sneha.{Guid.NewGuid():N}@example.com", "+91-9845011122",
            null, "Chennai", "Tamil Nadu", "600001"));
        Assert.Equal(HttpStatusCode.Created, custRes.StatusCode);
        var customer = await custRes.Content.ReadFromJsonAsync<CustomerDetailDto>(JsonOptions);
        Assert.NotNull(customer);

        var startDate = DateTime.UtcNow.Date.AddDays(-10);
        var polRes = await adminClient.PostAsJsonAsync("/api/policies", new CreatePolicyRequest(
            customer.Id, PolicyCategory.Health, "Family Health Shield", 200000.00m, 9500.00m,
            startDate, startDate.AddYears(1)));
        Assert.Equal(HttpStatusCode.Created, polRes.StatusCode);
        var policy = await polRes.Content.ReadFromJsonAsync<PolicyDetailDto>(JsonOptions);
        Assert.NotNull(policy);

        // KycExecutive cannot create claims (403)
        var forbiddenCreate = await kycClient.PostAsJsonAsync("/api/claims", new CreateClaimRequest(
            customer.Id, policy.Id, "Unauthorized Claim", "Should be rejected by policy",
            DateTime.UtcNow.Date, 10000m, ClaimPriority.Medium));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);

        // Exceeding policy coverage returns 422
        var overCoverage = await claimsClient.PostAsJsonAsync("/api/claims", new CreateClaimRequest(
            customer.Id, policy.Id, "Excessive Claim", "Amount exceeds coverage limit",
            DateTime.UtcNow.Date, 350000m, ClaimPriority.High));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, overCoverage.StatusCode);

        // Create Draft claim
        var draftRes = await claimsClient.PostAsJsonAsync("/api/claims", new CreateClaimRequest(
            customer.Id, policy.Id, "Apollo Hospitalization", "Emergency appendicitis surgery expenses",
            DateTime.UtcNow.Date.AddDays(-2), 45000.75m, ClaimPriority.High, SubmitImmediately: false));
        Assert.Equal(HttpStatusCode.Created, draftRes.StatusCode);
        var claim = await draftRes.Content.ReadFromJsonAsync<ClaimDetailDto>(JsonOptions);
        Assert.NotNull(claim);
        Assert.StartsWith("CLM-", claim.ClaimNumber);
        Assert.Equal(ClaimStatus.Draft, claim.Status);

        // Skipping Draft -> Closed must fail (422)
        var badTransition = await claimsClient.PostAsJsonAsync($"/api/claims/{claim.Id}/transition",
            new TransitionClaimStatusRequest(ClaimStatus.Closed, "Skipping stages", claim.RowVersion));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badTransition.StatusCode);

        // Progress through valid lifecycle up to ApprovalPending
        var stages = new[]
        {
            ClaimStatus.Submitted,
            ClaimStatus.UnderReview,
            ClaimStatus.VerificationPending,
            ClaimStatus.ApprovalPending
        };

        var current = claim;
        foreach (var next in stages)
        {
            var tRes = await claimsClient.PostAsJsonAsync($"/api/claims/{current.Id}/transition",
                new TransitionClaimStatusRequest(next, $"Moved to {next}", current.RowVersion));
            Assert.Equal(HttpStatusCode.OK, tRes.StatusCode);
            current = await tRes.Content.ReadFromJsonAsync<ClaimDetailDto>(JsonOptions);
            Assert.NotNull(current);
            Assert.Equal(next, current.Status);
        }

        // ClaimsExecutive must NOT be allowed to self-approve (403 Forbidden)
        var selfApproveRes = await claimsClient.PostAsJsonAsync($"/api/claims/{current.Id}/transition",
            new TransitionClaimStatusRequest(ClaimStatus.Approved, "Self approving", current.RowVersion));
        Assert.Equal(HttpStatusCode.Forbidden, selfApproveRes.StatusCode);

        // OperationsManager CAN approve with mandatory reason
        var managerApproveRes = await managerClient.PostAsJsonAsync($"/api/claims/{current.Id}/transition",
            new TransitionClaimStatusRequest(ClaimStatus.Approved, "Verified bills and policy active", current.RowVersion));
        Assert.Equal(HttpStatusCode.OK, managerApproveRes.StatusCode);
        var approved = await managerApproveRes.Content.ReadFromJsonAsync<ClaimDetailDto>(JsonOptions);
        Assert.NotNull(approved);
        Assert.Equal(ClaimStatus.Approved, approved.Status);
        Assert.Equal(45000.75m, approved.ApprovedAmount);
        Assert.True(approved.StatusHistory.Count >= 6);

        // Stale RowVersion must return 409 Conflict
        var staleAssign = await claimsClient.PatchAsJsonAsync($"/api/claims/{current.Id}/assign",
            new AssignClaimRequest(null, current.RowVersion));
        Assert.Equal(HttpStatusCode.Conflict, staleAssign.StatusCode);

        // Verify AuditLogs persisted
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimBridgeDbContext>();
        Assert.True(await db.AuditLogs.AnyAsync(a =>
            a.Action == "ClaimStatusTransitioned" && a.EntityId == claim.Id.ToString()));
    }
}
