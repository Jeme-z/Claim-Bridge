using System.Net;
using System.Net.Http.Json;
using ClaimBridge.Application.Health;
using ClaimBridge.Domain.Common;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace ClaimBridge.IntegrationTests;

public sealed class HealthEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public HealthEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetHealth_WithoutConnectionString_ReturnsHealthyAndNotConfigured()
    {
        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = ""
                });
            });
        }).CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Correlation-Id"));

        var payload = await response.Content.ReadFromJsonAsync<SystemHealthDto>();
        Assert.NotNull(payload);
        Assert.Equal(OrganizationConstants.PlatformName, payload.Service);
        Assert.Equal(OrganizationConstants.DemoOrganizationName, payload.Organization);
        Assert.Equal("Healthy", payload.Status);
        Assert.Equal("NotConfigured", payload.DatabaseStatus);
    }

    [Fact]
    public async Task GetHealth_WithRealSqlServer_ReturnsConnected()
    {
        var connectionString = TestEnvHelper.GetDefaultConnectionString();
        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = connectionString
                });
            });
        }).CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<SystemHealthDto>();
        Assert.NotNull(payload);
        Assert.Equal("Healthy", payload.Status);
        Assert.Equal("Connected", payload.DatabaseStatus);
    }
}
