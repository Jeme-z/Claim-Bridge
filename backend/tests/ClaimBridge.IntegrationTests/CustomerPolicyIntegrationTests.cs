using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimBridge.Application.Auth;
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

public sealed class CustomerPolicyIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string TestJwtSecret = "IntegrationTest_CustomerPolicy_Secret_Key_32_Bytes_Long_555";
    private const string TestDemoPassword = "ClaimBridge!TestPassword2026";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _testConnectionString;

    public CustomerPolicyIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _testConnectionString = TestEnvHelper.GetDefaultConnectionString().Replace(
            "Database=ClaimBridgeDb;",
            "Database=ClaimBridgeDb_CustPolTest;",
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
    public async Task Rbac_ShouldBlockClaimsExecutiveFromCreatingCustomersOrPolicies()
    {
        using var claimsClient = await LoginAsAsync("claims@abcassurance.local");

        var customerRes = await claimsClient.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            "Forbidden Customer", $"forbid.{Guid.NewGuid():N}@example.com", "+91-9000011111",
            null, "Mumbai", "Maharashtra", "400001"));
        Assert.Equal(HttpStatusCode.Forbidden, customerRes.StatusCode);

        var policyRes = await claimsClient.PostAsJsonAsync("/api/policies", new CreatePolicyRequest(
            1, PolicyCategory.Motor, "Motor Basic", 250000m, 8000m,
            DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddYears(1)));
        Assert.Equal(HttpStatusCode.Forbidden, policyRes.StatusCode);
    }

    [Fact]
    public async Task CustomerAndPolicyLifecycle_ShouldPersistDecimalValuesEnforceRulesAndConcurrency()
    {
        using var kycClient = await LoginAsAsync("kyc@abcassurance.local");
        using var adminClient = await LoginAsAsync("admin@abcassurance.local");

        var uniqueEmail = $"vikas.{Guid.NewGuid():N}@example.com";
        var createCustRes = await kycClient.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            "Vikas Deshpande", uniqueEmail, "+91-9811122233",
            "18 FC Road", "Pune", "Maharashtra", "411004"));
        Assert.Equal(HttpStatusCode.Created, createCustRes.StatusCode);

        var customer = await createCustRes.Content.ReadFromJsonAsync<CustomerDetailDto>(JsonOptions);
        Assert.NotNull(customer);
        Assert.StartsWith("CUST-", customer.CustomerCode);
        Assert.Equal(KycStatus.Pending, customer.KycStatus);

        // Duplicate email must return 409 Conflict
        var dupRes = await kycClient.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            "Duplicate Vikas", uniqueEmail, "+91-9811122234", null, null, null, null));
        Assert.Equal(HttpStatusCode.Conflict, dupRes.StatusCode);

        // KYC Executive verifies KYC
        var verifyRes = await kycClient.PatchAsJsonAsync($"/api/customers/{customer.Id}/status",
            new UpdateCustomerStatusRequest(CustomerStatus.Active, KycStatus.Verified));
        Assert.Equal(HttpStatusCode.OK, verifyRes.StatusCode);

        // SystemAdmin issues a Motor Policy
        var start = new DateTime(2026, 12, 1);
        var createPolRes = await adminClient.PostAsJsonAsync("/api/policies", new CreatePolicyRequest(
            customer.Id, PolicyCategory.Motor, "Comprehensive Motor Gold", 750000.50m, 18450.75m,
            start, start.AddYears(1)));
        Assert.Equal(HttpStatusCode.Created, createPolRes.StatusCode);

        var policy = await createPolRes.Content.ReadFromJsonAsync<PolicyDetailDto>(JsonOptions);
        Assert.NotNull(policy);
        Assert.StartsWith("POL-MTR-", policy.PolicyNumber);
        Assert.Equal(750000.50m, policy.CoverageAmount);
        Assert.Equal(18450.75m, policy.PremiumAmount);

        // Search policies by category and customerId
        var searchPolRes = await adminClient.GetAsync($"/api/policies?category=Motor&customerId={customer.Id}");
        Assert.Equal(HttpStatusCode.OK, searchPolRes.StatusCode);
        var polPage = await searchPolRes.Content.ReadFromJsonAsync<PagedResult<PolicyListItemDto>>(JsonOptions);
        Assert.NotNull(polPage);
        Assert.Single(polPage.Items);

        // Update policy status succeeds with current RowVersion
        var statusUpdateRes = await adminClient.PatchAsJsonAsync($"/api/policies/{policy.Id}/status",
            new UpdatePolicyStatusRequest(PolicyStatus.Lapsed, policy.RowVersion));
        Assert.Equal(HttpStatusCode.OK, statusUpdateRes.StatusCode);

        // Re-submitting with stale RowVersion must trigger 409 Conflict
        var staleRes = await adminClient.PatchAsJsonAsync($"/api/policies/{policy.Id}/status",
            new UpdatePolicyStatusRequest(PolicyStatus.Cancelled, policy.RowVersion));
        Assert.Equal(HttpStatusCode.Conflict, staleRes.StatusCode);

        // Suspending customer blocks issuing new policies (422)
        await kycClient.PatchAsJsonAsync($"/api/customers/{customer.Id}/status",
            new UpdateCustomerStatusRequest(CustomerStatus.Suspended, KycStatus.Verified));

        var blockedPolRes = await adminClient.PostAsJsonAsync("/api/policies", new CreatePolicyRequest(
            customer.Id, PolicyCategory.Travel, "Global Travel Cover", 300000m, 4500m,
            start, start.AddDays(30)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blockedPolRes.StatusCode);

        // Audit logs recorded
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimBridgeDbContext>();
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "PolicyCreated" && a.EntityId == policy.Id.ToString()));
    }
}
