using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimBridge.Application.Auth;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Customers;
using ClaimBridge.Application.Support;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimBridge.IntegrationTests;

public sealed class SupportIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string TestJwtSecret = "IntegrationTest_Support_Secret_Key_32_Bytes_Long_222";
    private const string TestDemoPassword = "ClaimBridge!TestPassword2026";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _testConnectionString;

    public SupportIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _testConnectionString = TestEnvHelper.GetDefaultConnectionString().Replace(
            "Database=ClaimBridgeDb;",
            "Database=ClaimBridgeDb_SupportTest;",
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
    public async Task SupportTicketWorkflow_ShouldEnforceRbacMessagesAndResolutionNotes()
    {
        using var adminClient = await LoginAsAsync("admin@abcassurance.local");
        using var supportClient = await LoginAsAsync("support@abcassurance.local");
        using var claimsClient = await LoginAsAsync("claims@abcassurance.local");
        using var docsClient = await LoginAsAsync("docs@abcassurance.local");

        var custRes = await adminClient.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            "Lakshmi Narayanan", $"lakshmi.{Guid.NewGuid():N}@example.com", "+91-9841011223",
            null, "Madurai", "Tamil Nadu", "625001"));
        var customer = await custRes.Content.ReadFromJsonAsync<CustomerDetailDto>(JsonOptions);
        Assert.NotNull(customer);

        // DocumentationExecutive lacks SupportRead (403)
        var forbiddenRead = await docsClient.GetAsync("/api/support/tickets");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenRead.StatusCode);

        // ClaimsExecutive has SupportRead (200) but lacks SupportWrite (403)
        var claimsRead = await claimsClient.GetAsync("/api/support/tickets");
        Assert.Equal(HttpStatusCode.OK, claimsRead.StatusCode);

        var forbiddenCreate = await claimsClient.PostAsJsonAsync("/api/support/tickets", new CreateSupportTicketRequest(
            customer.Id, null, TicketCategory.ClaimInquiry, TicketPriority.Medium,
            "Read-only check", "Should fail write policy", null));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);

        // CustomerServiceAssociate creates ticket
        var createRes = await supportClient.PostAsJsonAsync("/api/support/tickets", new CreateSupportTicketRequest(
            customer.Id, null, TicketCategory.DocumentHelp, TicketPriority.High,
            "Need help uploading repaired invoice PDF", "Customer saw upload error on browser.", null));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var ticket = await createRes.Content.ReadFromJsonAsync<SupportTicketDetailDto>(JsonOptions);
        Assert.NotNull(ticket);
        Assert.StartsWith("TKT-", ticket.TicketNumber);
        Assert.Equal(TicketStatus.New, ticket.Status);

        // Assign to CustomerServiceAssociate -> transitions New -> Assigned
        var assignees = await supportClient.GetFromJsonAsync<List<AssigneeOptionDto>>("/api/support/assignees", JsonOptions);
        var csa = assignees!.First(a => a.JobTitle == "Customer Service Associate");

        var assignRes = await supportClient.PatchAsJsonAsync($"/api/support/tickets/{ticket.Id}/assign",
            new AssignSupportTicketRequest(csa.Id, ticket.RowVersion));
        Assert.Equal(HttpStatusCode.OK, assignRes.StatusCode);
        var assignedTicket = await assignRes.Content.ReadFromJsonAsync<SupportTicketDetailDto>(JsonOptions);
        Assert.Equal(TicketStatus.Assigned, assignedTicket!.Status);

        // Move to WaitingOnCustomer
        var waitRes = await supportClient.PatchAsJsonAsync($"/api/support/tickets/{ticket.Id}/status",
            new UpdateSupportTicketStatusRequest(TicketStatus.WaitingOnCustomer, null, assignedTicket.RowVersion));
        Assert.Equal(HttpStatusCode.OK, waitRes.StatusCode);
        var waitingTicket = await waitRes.Content.ReadFromJsonAsync<SupportTicketDetailDto>(JsonOptions);

        // Post internal staff note + simulated customer reply (auto-reopens WaitingOnCustomer -> InProgress)
        var noteRes = await supportClient.PostAsJsonAsync($"/api/support/tickets/{ticket.Id}/messages",
            new AddTicketMessageRequest(TicketSenderType.Employee, IsInternal: true, "Guided customer over phone."));
        Assert.Equal(HttpStatusCode.OK, noteRes.StatusCode);

        var custMsgRes = await supportClient.PostAsJsonAsync($"/api/support/tickets/{ticket.Id}/messages",
            new AddTicketMessageRequest(TicketSenderType.CustomerSimulated, IsInternal: false, "Uploaded PDF successfully now."));
        Assert.Equal(HttpStatusCode.OK, custMsgRes.StatusCode);
        var afterReply = await custMsgRes.Content.ReadFromJsonAsync<SupportTicketDetailDto>(JsonOptions);
        Assert.Equal(TicketStatus.InProgress, afterReply!.Status);
        Assert.Equal(2, afterReply.Messages.Count);

        // Resolving without ResolutionNotes must fail (422)
        var missingNotes = await supportClient.PatchAsJsonAsync($"/api/support/tickets/{ticket.Id}/status",
            new UpdateSupportTicketStatusRequest(TicketStatus.Resolved, null, afterReply.RowVersion));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, missingNotes.StatusCode);

        // Stale RowVersion check (409 Conflict)
        var staleStatus = await supportClient.PatchAsJsonAsync($"/api/support/tickets/{ticket.Id}/status",
            new UpdateSupportTicketStatusRequest(TicketStatus.Resolved, "Stale", waitingTicket!.RowVersion));
        Assert.Equal(HttpStatusCode.Conflict, staleStatus.StatusCode);

        // Resolve with ResolutionNotes succeeds
        var resolveRes = await supportClient.PatchAsJsonAsync($"/api/support/tickets/{ticket.Id}/status",
            new UpdateSupportTicketStatusRequest(TicketStatus.Resolved, "Customer successfully uploaded document v2.", afterReply.RowVersion));
        Assert.Equal(HttpStatusCode.OK, resolveRes.StatusCode);
        var resolved = await resolveRes.Content.ReadFromJsonAsync<SupportTicketDetailDto>(JsonOptions);
        Assert.Equal(TicketStatus.Resolved, resolved!.Status);
        Assert.NotNull(resolved.ResolvedAt);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimBridgeDbContext>();
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "SupportTicketCreated" && a.EntityId == ticket.Id.ToString()));
    }
}
