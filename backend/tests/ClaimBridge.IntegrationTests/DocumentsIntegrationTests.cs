using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimBridge.Application.Auth;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Customers;
using ClaimBridge.Application.Documents;
using ClaimBridge.Application.Policies;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace ClaimBridge.IntegrationTests;

public sealed class DocumentsIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string TestJwtSecret = "IntegrationTest_Documents_Secret_Key_32_Bytes_Long_888";
    private const string TestDemoPassword = "ClaimBridge!TestPassword2026";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _testConnectionString;
    private readonly string _tempStorageDir;

    public DocumentsIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _testConnectionString = TestEnvHelper.GetDefaultConnectionString().Replace(
            "Database=ClaimBridgeDb;",
            "Database=ClaimBridgeDb_DocsTest;",
            StringComparison.OrdinalIgnoreCase);

        _tempStorageDir = Path.Combine(Path.GetTempPath(), $"claimbridge-doc-tests-{Guid.NewGuid():N}");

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
                    ["RateLimiting:AuthPermitLimit"] = "200",
                    ["Storage:Provider"] = "Local",
                    ["Storage:LocalRootPath"] = _tempStorageDir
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

    public Task DisposeAsync()
    {
        if (Directory.Exists(_tempStorageDir))
        {
            Directory.Delete(_tempStorageDir, recursive: true);
        }
        return Task.CompletedTask;
    }

    private async Task<HttpClient> LoginAsAsync(string email)
    {
        var client = _factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, TestDemoPassword));
        res.EnsureSuccessStatusCode();
        var auth = await res.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private static MultipartFormDataContent CreatePdfUploadForm(
        int customerId,
        int claimId,
        string category,
        string fileName,
        byte[] contentBytes,
        int? replacesDocumentId = null)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(customerId.ToString()), "customerId");
        form.Add(new StringContent(claimId.ToString()), "claimId");
        form.Add(new StringContent(category), "category");
        if (replacesDocumentId.HasValue)
        {
            form.Add(new StringContent(replacesDocumentId.Value.ToString()), "replacesDocumentId");
        }

        var fileContent = new ByteArrayContent(contentBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(fileContent, "file", fileName);
        return form;
    }

    [Fact]
    public async Task DocumentVerificationWorkflow_ShouldValidateBytesEnforceChecklistAndProtectDownloads()
    {
        using var adminClient = await LoginAsAsync("admin@abcassurance.local");
        using var docsClient = await LoginAsAsync("docs@abcassurance.local");
        using var supportClient = await LoginAsAsync("support@abcassurance.local");
        using var anonClient = _factory.CreateClient();

        // Setup customer, policy, and claim
        var custRes = await adminClient.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            "Meenakshi Sundaram", $"meenakshi.{Guid.NewGuid():N}@example.com", "+91-9840011223",
            null, "Coimbatore", "Tamil Nadu", "641001"));
        var customer = await custRes.Content.ReadFromJsonAsync<CustomerDetailDto>(JsonOptions);
        Assert.NotNull(customer);

        var startDate = DateTime.UtcNow.Date.AddDays(-5);
        var polRes = await adminClient.PostAsJsonAsync("/api/policies", new CreatePolicyRequest(
            customer.Id, PolicyCategory.Property, "Home Fire & Flood", 1500000m, 12000m,
            startDate, startDate.AddYears(1)));
        var policy = await polRes.Content.ReadFromJsonAsync<PolicyDetailDto>(JsonOptions);
        Assert.NotNull(policy);

        var clmRes = await adminClient.PostAsJsonAsync("/api/claims", new CreateClaimRequest(
            customer.Id, policy.Id, "Roof Water Damage", "Heavy monsoon leakage repair estimate",
            DateTime.UtcNow.Date.AddDays(-1), 65000m, ClaimPriority.Medium));
        var claim = await clmRes.Content.ReadFromJsonAsync<ClaimDetailDto>(JsonOptions);
        Assert.NotNull(claim);

        // Spoofed PDF bytes must be rejected (422)
        using var badForm = CreatePdfUploadForm(
            customer.Id, claim.Id, "RepairEstimate", "fake.pdf",
            Encoding.ASCII.GetBytes("MZ_NOT_A_PDF"));
        var badUploadRes = await docsClient.PostAsync("/api/documents/upload", badForm);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badUploadRes.StatusCode);

        // Valid PDF upload starts as Received (never auto-verified)
        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj\n<<>>\nendobj\n%%EOF");
        using var validForm = CreatePdfUploadForm(
            customer.Id, claim.Id, "RepairEstimate", "estimate-v1.pdf", pdfBytes);
        var uploadRes = await docsClient.PostAsync("/api/documents/upload", validForm);
        Assert.Equal(HttpStatusCode.Created, uploadRes.StatusCode);

        var docV1 = await uploadRes.Content.ReadFromJsonAsync<DocumentDetailDto>(JsonOptions);
        Assert.NotNull(docV1);
        Assert.Equal(DocumentStatus.Received, docV1.Status);
        Assert.Equal(1, docV1.Version);
        Assert.Equal(64, docV1.Sha256Checksum.Length);

        // Unauthenticated download rejected (401)
        var unauthDownload = await anonClient.GetAsync($"/api/documents/{docV1.Id}/download");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthDownload.StatusCode);

        // Support associate lacks DocumentsVerify (403 Forbidden)
        var forbiddenVerify = await supportClient.PatchAsJsonAsync($"/api/documents/{docV1.Id}/verify",
            new VerifyDocumentRequest(DocumentStatus.Verified, "Looks good", null, docV1.RowVersion));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenVerify.StatusCode);

        // Cannot verify without checklist items (422)
        var noChecklistVerify = await docsClient.PatchAsJsonAsync($"/api/documents/{docV1.Id}/verify",
            new VerifyDocumentRequest(DocumentStatus.Verified, "No checklist", null, docV1.RowVersion));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noChecklistVerify.StatusCode);

        // Requesting replacement requires reason (422)
        var missingReasonRes = await docsClient.PatchAsJsonAsync($"/api/documents/{docV1.Id}/verify",
            new VerifyDocumentRequest(DocumentStatus.ReplacementRequired, null, null, docV1.RowVersion));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, missingReasonRes.StatusCode);

        // Mark v1 as ReplacementRequired with reason
        var replaceReqRes = await docsClient.PatchAsJsonAsync($"/api/documents/{docV1.Id}/verify",
            new VerifyDocumentRequest(DocumentStatus.ReplacementRequired, "Scan is cropped", "Upload full page with seal", docV1.RowVersion));
        Assert.Equal(HttpStatusCode.OK, replaceReqRes.StatusCode);

        // Upload v2 replacement
        var pdfV2Bytes = Encoding.ASCII.GetBytes("%PDF-1.4\n%VerifiedClearScan\n%%EOF");
        using var v2Form = CreatePdfUploadForm(
            customer.Id, claim.Id, "RepairEstimate", "estimate-v2.pdf", pdfV2Bytes, docV1.Id);
        var v2Res = await docsClient.PostAsync("/api/documents/upload", v2Form);
        Assert.Equal(HttpStatusCode.Created, v2Res.StatusCode);
        var docV2 = await v2Res.Content.ReadFromJsonAsync<DocumentDetailDto>(JsonOptions);
        Assert.NotNull(docV2);
        Assert.Equal(2, docV2.Version);
        Assert.Equal(docV1.Id, docV2.ReplacesDocumentId);

        // Add passing checklist item & mark Verified
        var checkRes = await docsClient.PostAsJsonAsync($"/api/documents/{docV2.Id}/checklist",
            new UpsertChecklistItemRequest("Contractor stamp and estimate total legible", true, "Verified clear"));
        Assert.Equal(HttpStatusCode.OK, checkRes.StatusCode);
        var checkedDoc = await checkRes.Content.ReadFromJsonAsync<DocumentDetailDto>(JsonOptions);
        Assert.NotNull(checkedDoc);

        var verifyRes = await docsClient.PatchAsJsonAsync($"/api/documents/{docV2.Id}/verify",
            new VerifyDocumentRequest(DocumentStatus.Verified, "All checks passed", null, checkedDoc.RowVersion));
        Assert.Equal(HttpStatusCode.OK, verifyRes.StatusCode);
        var verifiedDoc = await verifyRes.Content.ReadFromJsonAsync<DocumentDetailDto>(JsonOptions);
        Assert.NotNull(verifiedDoc);
        Assert.Equal(DocumentStatus.Verified, verifiedDoc.Status);
        Assert.NotNull(verifiedDoc.VerifiedAt);

        // Protected download streams back exact bytes & logs DocumentAccessLog(Download)
        var downloadRes = await docsClient.GetAsync($"/api/documents/{docV2.Id}/download");
        Assert.Equal(HttpStatusCode.OK, downloadRes.StatusCode);
        var downloadedBytes = await downloadRes.Content.ReadAsByteArrayAsync();
        Assert.Equal(pdfV2Bytes, downloadedBytes);

        var detailAfterDownload = await docsClient.GetFromJsonAsync<DocumentDetailDto>($"/api/documents/{docV2.Id}", JsonOptions);
        Assert.NotNull(detailAfterDownload);
        Assert.Contains(detailAfterDownload.AccessHistory, h => h.AccessType == DocumentAccessType.Download);
    }
}
