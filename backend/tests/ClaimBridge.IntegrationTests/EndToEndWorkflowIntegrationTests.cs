using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimBridge.Application.Approvals;
using ClaimBridge.Application.Audit;
using ClaimBridge.Application.Auth;
using ClaimBridge.Application.Cases;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Application.Customers;
using ClaimBridge.Application.Documents;
using ClaimBridge.Application.Policies;
using ClaimBridge.Application.Reporting;
using ClaimBridge.Application.Support;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace ClaimBridge.IntegrationTests;

public sealed class EndToEndWorkflowIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string TestJwtSecret = "IntegrationTest_E2E_QA_Secret_Key_32_Bytes_Long_777";
    private const string TestDemoPassword = "ClaimBridge!TestPassword2026";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _testConnectionString;

    public EndToEndWorkflowIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _testConnectionString = TestEnvHelper.GetDefaultConnectionString().Replace(
            "Database=ClaimBridgeDb;",
            "Database=ClaimBridgeDb_QaE2eTest;",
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
    public async Task FullEnterpriseWorkflow_ShouldVerifySecurityHeadersCrossModuleFlowAndAuditIntegrity()
    {
        using var adminClient = await LoginAsAsync("admin@abcassurance.local");
        using var claimsClient = await LoginAsAsync("claims@abcassurance.local");
        using var docsClient = await LoginAsAsync("docs@abcassurance.local");
        using var backOfficeClient = await LoginAsAsync("backoffice@abcassurance.local");
        using var managerClient = await LoginAsAsync("manager@abcassurance.local");
        using var supportClient = await LoginAsAsync("support@abcassurance.local");
        using var financeClient = await LoginAsAsync("finance@abcassurance.local");

        // 0. Verify Security Headers & Correlation ID on /api/health
        var healthRes = await adminClient.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, healthRes.StatusCode);
        Assert.True(healthRes.Headers.Contains("X-Correlation-Id"));
        Assert.Equal("nosniff", healthRes.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", healthRes.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("strict-origin-when-cross-origin", healthRes.Headers.GetValues("Referrer-Policy").Single());

        // 1. Customer & Policy creation
        var custRes = await adminClient.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            "Ananya Deshmukh", $"ananya.{Guid.NewGuid():N}@example.com", "+91-9820012345",
            null, "Pune", "Maharashtra", "411001"));
        Assert.Equal(HttpStatusCode.Created, custRes.StatusCode);
        var customer = await custRes.Content.ReadFromJsonAsync<CustomerDetailDto>(JsonOptions);
        Assert.NotNull(customer);

        var startDate = DateTime.UtcNow.Date.AddDays(-20);
        var polRes = await adminClient.PostAsJsonAsync("/api/policies", new CreatePolicyRequest(
            customer.Id, PolicyCategory.Motor, "Comprehensive Auto Secure", 500000.00m, 14500.00m,
            startDate, startDate.AddYears(1)));
        Assert.Equal(HttpStatusCode.Created, polRes.StatusCode);
        var policy = await polRes.Content.ReadFromJsonAsync<PolicyDetailDto>(JsonOptions);
        Assert.NotNull(policy);

        // 2. Register Claim (Submitted) + transition through workflow
        var claimRes = await claimsClient.PostAsJsonAsync("/api/claims", new CreateClaimRequest(
            customer.Id, policy.Id, "Windshield and Fender Impact", "Expressway stone impact repair",
            DateTime.UtcNow.Date.AddDays(-2), 40000.00m, ClaimPriority.High, SubmitImmediately: true));
        Assert.Equal(HttpStatusCode.Created, claimRes.StatusCode);
        var claim = await claimRes.Content.ReadFromJsonAsync<ClaimDetailDto>(JsonOptions);
        Assert.NotNull(claim);

        var initialRowVersion = claim.RowVersion;

        var reviewRes = await claimsClient.PostAsJsonAsync($"/api/claims/{claim.Id}/transition",
            new TransitionClaimStatusRequest(ClaimStatus.UnderReview, "Initial review started", claim.RowVersion));
        Assert.Equal(HttpStatusCode.OK, reviewRes.StatusCode);
        claim = await reviewRes.Content.ReadFromJsonAsync<ClaimDetailDto>(JsonOptions);
        Assert.NotNull(claim);

        // Stale RowVersion must return 409 Conflict
        var staleTransition = await claimsClient.PostAsJsonAsync($"/api/claims/{claim.Id}/transition",
            new TransitionClaimStatusRequest(ClaimStatus.VerificationPending, "Stale check", initialRowVersion));
        Assert.Equal(HttpStatusCode.Conflict, staleTransition.StatusCode);

        // 3. Document Upload, Checklist & Verification
        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\n%MotorInvoice\n%%EOF");
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(customer.Id.ToString()), "customerId");
        form.Add(new StringContent(claim.Id.ToString()), "claimId");
        form.Add(new StringContent("RepairEstimate"), "category");
        var fileContent = new ByteArrayContent(pdfBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(fileContent, "file", "garage-invoice.pdf");

        var uploadRes = await docsClient.PostAsync("/api/documents/upload", form);
        Assert.Equal(HttpStatusCode.Created, uploadRes.StatusCode);
        var doc = await uploadRes.Content.ReadFromJsonAsync<DocumentDetailDto>(JsonOptions);
        Assert.NotNull(doc);

        var checkRes = await docsClient.PostAsJsonAsync($"/api/documents/{doc.Id}/checklist",
            new UpsertChecklistItemRequest("GST garage invoice stamp verified", true, "Matched workshop GSTIN"));
        Assert.Equal(HttpStatusCode.OK, checkRes.StatusCode);
        doc = await checkRes.Content.ReadFromJsonAsync<DocumentDetailDto>(JsonOptions);
        Assert.NotNull(doc);

        var verifyRes = await docsClient.PatchAsJsonAsync($"/api/documents/{doc.Id}/verify",
            new VerifyDocumentRequest(DocumentStatus.Verified, "Authentic repair invoice", null, doc.RowVersion));
        Assert.Equal(HttpStatusCode.OK, verifyRes.StatusCode);

        // 4. Operational Case created & commented
        var caseRes = await backOfficeClient.PostAsJsonAsync("/api/cases", new CreateCaseRequest(
            claim.Id, customer.Id, "Verify Workshop Cashless Dispatch",
            "Confirm repair workshop bank remittance record.", "Vendor Coordination",
            CasePriority.Medium, null, DateTime.UtcNow.AddDays(2)));
        Assert.Equal(HttpStatusCode.Created, caseRes.StatusCode);
        var opCase = await caseRes.Content.ReadFromJsonAsync<CaseDetailDto>(JsonOptions);
        Assert.NotNull(opCase);

        // 5. Move claim to ApprovalPending -> Approve -> Close
        foreach (var next in new[] { ClaimStatus.VerificationPending, ClaimStatus.ApprovalPending })
        {
            var tRes = await claimsClient.PostAsJsonAsync($"/api/claims/{claim.Id}/transition",
                new TransitionClaimStatusRequest(next, $"Moved to {next}", claim.RowVersion));
            Assert.Equal(HttpStatusCode.OK, tRes.StatusCode);
            claim = await tRes.Content.ReadFromJsonAsync<ClaimDetailDto>(JsonOptions);
            Assert.NotNull(claim);
        }

        var approveRes = await managerClient.PostAsJsonAsync($"/api/approvals/{claim.Id}/decide",
            new SubmitApprovalDecisionRequest(
                ApprovalDecision.Approved,
                34500.50m,
                "Approved per depreciation schedule and verified workshop invoice.",
                claim.RowVersion));
        Assert.Equal(HttpStatusCode.OK, approveRes.StatusCode);
        var approvalResult = await approveRes.Content.ReadFromJsonAsync<ApprovalHistoryItemDto>(JsonOptions);
        Assert.NotNull(approvalResult);
        Assert.Equal(34500.50m, approvalResult.DecisionAmount);

        claim = await claimsClient.GetFromJsonAsync<ClaimDetailDto>($"/api/claims/{claim.Id}", JsonOptions);
        Assert.NotNull(claim);
        var closeRes = await claimsClient.PostAsJsonAsync($"/api/claims/{claim.Id}/transition",
            new TransitionClaimStatusRequest(ClaimStatus.Closed, "Settlement disbursed", claim.RowVersion));
        Assert.Equal(HttpStatusCode.OK, closeRes.StatusCode);

        // 6. Customer Support Ticket linked & resolved
        var tktRes = await supportClient.PostAsJsonAsync("/api/support/tickets", new CreateSupportTicketRequest(
            customer.Id, claim.Id, TicketCategory.ClaimInquiry, TicketPriority.Medium,
            "Confirmation of NEFT payout UTR", "Customer asked for settlement confirmation.", null));
        Assert.Equal(HttpStatusCode.Created, tktRes.StatusCode);
        var ticket = await tktRes.Content.ReadFromJsonAsync<SupportTicketDetailDto>(JsonOptions);
        Assert.NotNull(ticket);

        var resolveRes = await supportClient.PatchAsJsonAsync($"/api/support/tickets/{ticket.Id}/status",
            new UpdateSupportTicketStatusRequest(TicketStatus.Resolved, "Shared UTR confirmation with customer.", ticket.RowVersion));
        Assert.Equal(HttpStatusCode.OK, resolveRes.StatusCode);

        // 7. Audit Trail + Management KPIs + MIS Report verify everything end-to-end
        var auditPage = await financeClient.GetFromJsonAsync<PagedResult<AuditLogDto>>(
            $"/api/audit/logs?search={claim.Id}&page=1&pageSize=20", JsonOptions);
        Assert.NotNull(auditPage);
        Assert.Contains(auditPage.Items, a => a.Action == "ClaimApprovalDecided" && a.EntityId == claim.Id.ToString());

        var mgmt = await managerClient.GetFromJsonAsync<ManagementDashboardDto>("/api/dashboard/management", JsonOptions);
        Assert.NotNull(mgmt);
        Assert.True(mgmt.ApprovedClaims >= 1);
        Assert.True(mgmt.TotalApprovedAmount >= 34500.50m);

        var reportCsvRes = await financeClient.GetAsync($"/api/reports/claims-summary/export?format=csv&search={claim.ClaimNumber}");
        Assert.Equal(HttpStatusCode.OK, reportCsvRes.StatusCode);
        var csvText = Encoding.UTF8.GetString(await reportCsvRes.Content.ReadAsByteArrayAsync());
        Assert.Contains(claim.ClaimNumber, csvText);
        Assert.Contains("34500.50", csvText);
    }
}
