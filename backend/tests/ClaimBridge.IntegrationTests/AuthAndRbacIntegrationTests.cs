using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClaimBridge.Application.Admin;
using ClaimBridge.Application.Auth;
using ClaimBridge.Domain.Authorization;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimBridge.IntegrationTests;

public sealed class AuthAndRbacIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string TestJwtSecret = "IntegrationTest_Jwt_Secret_Key_Minimum_32_Bytes_Long_987654";
    private const string TestDemoPassword = "ClaimBridge!TestPassword2026";

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _testConnectionString;

    public AuthAndRbacIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _testConnectionString = TestEnvHelper.GetDefaultConnectionString().Replace(
            "Database=ClaimBridgeDb;",
            "Database=ClaimBridgeDb_AuthTest;",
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

    private HttpClient CreateClientWithCookies() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true
        });

    [Fact]
    public async Task UnauthenticatedRequest_ToProtectedEndpoint_ShouldReturn401()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_AndRbacBoundaries_ShouldEnforceBackendPermissions()
    {
        using var claimsClient = CreateClientWithCookies();
        var claimsLogin = await claimsClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("claims@abcassurance.local", TestDemoPassword));
        Assert.Equal(HttpStatusCode.OK, claimsLogin.StatusCode);

        var claimsPayload = await claimsLogin.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(claimsPayload);
        Assert.Contains(RoleNames.ClaimsExecutive, claimsPayload.User.Roles);

        claimsClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", claimsPayload.AccessToken);

        // ClaimsExecutive must NOT access User or Department admin mutations
        var usersForbidden = await claimsClient.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Forbidden, usersForbidden.StatusCode);

        var deptForbidden = await claimsClient.PostAsJsonAsync("/api/departments",
            new CreateDepartmentRequest("TEST-FORBID", "Forbidden Dept", null));
        Assert.Equal(HttpStatusCode.Forbidden, deptForbidden.StatusCode);

        // SystemAdmin CAN manage departments, users, and roles
        using var adminClient = CreateClientWithCookies();
        var adminLogin = await adminClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@abcassurance.local", TestDemoPassword));
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);

        var adminPayload = await adminLogin.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(adminPayload);
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", adminPayload.AccessToken);

        var rolesRes = await adminClient.GetAsync("/api/roles");
        Assert.Equal(HttpStatusCode.OK, rolesRes.StatusCode);
        var roles = await rolesRes.Content.ReadFromJsonAsync<List<RoleDto>>();
        Assert.NotNull(roles);
        Assert.True(roles.Count >= 8);
    }

    [Fact]
    public async Task RefreshRotation_ReuseDetection_AndCsrfProtection_ShouldWorkCorrectly()
    {
        using var client = CreateClientWithCookies();
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("manager@abcassurance.local", TestDemoPassword));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var setCookieHeader = loginResponse.Headers.GetValues("Set-Cookie")
            .First(v => v.StartsWith("claimbridge_refresh=", StringComparison.Ordinal));
        var oldCookiePair = setCookieHeader.Split(';')[0];

        // Refresh without CSRF header must be blocked (403)
        using var noCsrfClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var noCsrfReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        noCsrfReq.Headers.Add("Cookie", oldCookiePair);
        var noCsrfRes = await noCsrfClient.SendAsync(noCsrfReq);
        Assert.Equal(HttpStatusCode.Forbidden, noCsrfRes.StatusCode);

        // Valid refresh rotates cookie and returns new access token
        var validReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        validReq.Headers.Add("X-Requested-With", "ClaimBridge");
        validReq.Headers.Add("Cookie", oldCookiePair);
        var validRefreshRes = await noCsrfClient.SendAsync(validReq);
        Assert.Equal(HttpStatusCode.OK, validRefreshRes.StatusCode);

        var rotatedCookiePair = validRefreshRes.Headers.GetValues("Set-Cookie")
            .First(v => v.StartsWith("claimbridge_refresh=", StringComparison.Ordinal))
            .Split(';')[0];
        Assert.NotEqual(oldCookiePair, rotatedCookiePair);

        // Replaying the old rotated refresh token triggers reuse detection and revokes all active sessions
        var replayReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        replayReq.Headers.Add("X-Requested-With", "ClaimBridge");
        replayReq.Headers.Add("Cookie", oldCookiePair);
        var replayRes = await noCsrfClient.SendAsync(replayReq);
        Assert.Equal(HttpStatusCode.Unauthorized, replayRes.StatusCode);

        // Even the newer rotated token is now revoked because reuse was detected
        var followUpReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        followUpReq.Headers.Add("X-Requested-With", "ClaimBridge");
        followUpReq.Headers.Add("Cookie", rotatedCookiePair);
        var followUpRes = await noCsrfClient.SendAsync(followUpReq);
        Assert.Equal(HttpStatusCode.Unauthorized, followUpRes.StatusCode);
    }

    [Fact]
    public async Task DeactivatingEmployee_ShouldImmediatelyRejectExistingJwtAndBlockLogin()
    {
        using var adminClient = CreateClientWithCookies();
        var adminLogin = await adminClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@abcassurance.local", TestDemoPassword));
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(adminAuth);
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        var empCode = $"EMP-{Guid.NewGuid():N}"[..12].ToUpperInvariant();
        var empEmail = $"temp.{Guid.NewGuid():N}@abcassurance.local";
        var createRes = await adminClient.PostAsJsonAsync("/api/users", new CreateEmployeeRequest(
            empCode,
            "Temporary Reviewer",
            empEmail,
            "TempPass!2026Strong",
            "Process Associate",
            null,
            [RoleNames.ClaimsExecutive]));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var createdUser = await createRes.Content.ReadFromJsonAsync<EmployeeListItemDto>();
        Assert.NotNull(createdUser);

        // Employee logs in and accesses /api/auth/me
        using var empClient = CreateClientWithCookies();
        var empLogin = await empClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(empEmail, "TempPass!2026Strong"));
        Assert.Equal(HttpStatusCode.OK, empLogin.StatusCode);
        var empAuth = await empLogin.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(empAuth);
        empClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", empAuth.AccessToken);

        var meBefore = await empClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meBefore.StatusCode);

        // Admin deactivates employee
        var deactivateRes = await adminClient.PatchAsJsonAsync(
            $"/api/users/{createdUser.Id}/status",
            new UpdateEmployeeStatusRequest(false));
        Assert.Equal(HttpStatusCode.OK, deactivateRes.StatusCode);

        // Existing valid JWT must be rejected immediately (401)
        var meAfter = await empClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meAfter.StatusCode);

        // Subsequent login blocked (403)
        var blockedLogin = await empClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(empEmail, "TempPass!2026Strong"));
        Assert.Equal(HttpStatusCode.Forbidden, blockedLogin.StatusCode);
    }

    [Fact]
    public async Task PasswordResetWorkflow_ShouldResetPasswordAndAuditAction()
    {
        using var adminClient = CreateClientWithCookies();
        var adminLogin = await adminClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@abcassurance.local", TestDemoPassword));
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(adminAuth);
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        var empEmail = $"reset.{Guid.NewGuid():N}@abcassurance.local";
        var createRes = await adminClient.PostAsJsonAsync("/api/users", new CreateEmployeeRequest(
            $"RST-{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
            "Reset Test Employee",
            empEmail,
            "InitialPass!2026",
            "Documentation Executive",
            null,
            [RoleNames.DocumentationExecutive]));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        using var anonClient = CreateClientWithCookies();
        var forgotRes = await anonClient.PostAsJsonAsync("/api/auth/forgot-password",
            new ForgotPasswordRequest(empEmail));
        Assert.Equal(HttpStatusCode.Accepted, forgotRes.StatusCode);
        var forgotPayload = await forgotRes.Content.ReadFromJsonAsync<ForgotPasswordResponse>();
        Assert.NotNull(forgotPayload);
        Assert.False(string.IsNullOrWhiteSpace(forgotPayload.DevelopmentResetToken));

        var resetRes = await anonClient.PostAsJsonAsync("/api/auth/reset-password",
            new ResetPasswordRequest(empEmail, forgotPayload.DevelopmentResetToken!, "RotatedPass!2026New"));
        Assert.Equal(HttpStatusCode.NoContent, resetRes.StatusCode);

        // Old password rejected, new password succeeds
        var oldLogin = await anonClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(empEmail, "InitialPass!2026"));
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        var newLogin = await anonClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(empEmail, "RotatedPass!2026New"));
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);

        // Verify audit record exists
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimBridgeDbContext>();
        var auditRecorded = await db.AuditLogs.AnyAsync(a =>
            a.UserEmail == empEmail && a.Action == "PasswordResetCompleted");
        Assert.True(auditRecorded);
    }
}
