using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimBridge.Application.Admin;
using ClaimBridge.Application.Audit;
using ClaimBridge.Application.Auth;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Common;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimBridge.IntegrationTests;

public sealed class AuditAndSettingsIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string TestJwtSecret = "IntegrationTest_Audit_Secret_Key_32_Bytes_Long_333";
    private const string TestDemoPassword = "ClaimBridge!TestPassword2026";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _testConnectionString;

    public AuditAndSettingsIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _testConnectionString = TestEnvHelper.GetDefaultConnectionString().Replace(
            "Database=ClaimBridgeDb;",
            "Database=ClaimBridgeDb_AuditTest;",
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
    public async Task AuditEndpoints_ShouldEnforceRbacAndPreventModificationOrDeletion()
    {
        using var adminClient = await LoginAsAsync("admin@abcassurance.local");
        using var financeClient = await LoginAsAsync("finance@abcassurance.local");
        using var claimsClient = await LoginAsAsync("claims@abcassurance.local");

        // ClaimsExecutive cannot read audit logs or system settings (403)
        var forbiddenAudit = await claimsClient.GetAsync("/api/audit/logs");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAudit.StatusCode);

        var forbiddenSettings = await claimsClient.GetAsync("/api/admin/settings");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenSettings.StatusCode);

        // SystemAdmin updates a SystemSetting (records SystemSettingUpdated audit log)
        var settingsRes = await adminClient.GetFromJsonAsync<List<SystemSettingDto>>("/api/admin/settings", JsonOptions);
        Assert.NotNull(settingsRes);
        Assert.Contains(settingsRes, s => s.Key == "Documents.MaxUploadSizeMb");

        var updateRes = await adminClient.PutAsJsonAsync("/api/admin/settings/Documents.MaxUploadSizeMb",
            new UpdateSystemSettingRequest("12", "Updated max upload limit"));
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);

        // FinancialAnalyst CAN search filtered audit logs
        var logsPage = await financeClient.GetFromJsonAsync<PagedResult<AuditLogDto>>(
            "/api/audit/logs?entityType=SystemSetting", JsonOptions);
        Assert.NotNull(logsPage);
        Assert.Contains(logsPage.Items, l => l.Action == "SystemSettingUpdated" && l.EntityId == "Documents.MaxUploadSizeMb");

        // EF Core immutability rule blocks modifying or deleting AuditLogs
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimBridgeDbContext>();
        var existingLog = await db.AuditLogs.FirstAsync();

        existingLog.Action = "TamperedAction";
        var modEx = await Assert.ThrowsAsync<BusinessRuleException>(() => db.SaveChangesAsync());
        Assert.Equal("audit_record_immutable", modEx.ErrorCode);

        db.Entry(existingLog).State = EntityState.Deleted;
        var delEx = await Assert.ThrowsAsync<BusinessRuleException>(() => db.SaveChangesAsync());
        Assert.Equal("audit_record_immutable", delEx.ErrorCode);
    }
}
