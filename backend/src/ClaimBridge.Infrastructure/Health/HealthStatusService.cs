using System.Reflection;
using ClaimBridge.Application.Common.Options;
using ClaimBridge.Application.Health;
using ClaimBridge.Domain.Common;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ClaimBridge.Infrastructure.Health;

public sealed class HealthStatusService : IHealthStatusService
{
    private readonly IHostEnvironment _environment;
    private readonly IOptions<JwtOptions> _jwtOptions;
    private readonly IConfiguration _configuration;
    private readonly ClaimBridgeDbContext _dbContext;
    private readonly ILogger<HealthStatusService> _logger;

    public HealthStatusService(
        IHostEnvironment environment,
        IOptions<JwtOptions> jwtOptions,
        IConfiguration configuration,
        ClaimBridgeDbContext dbContext,
        ILogger<HealthStatusService> logger)
    {
        _environment = environment;
        _jwtOptions = jwtOptions;
        _configuration = configuration;
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<SystemHealthDto> GetHealthAsync(CancellationToken cancellationToken = default)
    {
        var jwtSecret = _jwtOptions.Value.Secret;
        var jwtSecretConfigured = !string.IsNullOrWhiteSpace(jwtSecret)
            && !jwtSecret.StartsWith("REPLACE_WITH", StringComparison.OrdinalIgnoreCase)
            && jwtSecret.Length >= 32;

        var databaseStatus = await CheckDatabaseAsync(cancellationToken);
        var version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "1.0.0";

        return new SystemHealthDto(
            Service: OrganizationConstants.PlatformName,
            Organization: OrganizationConstants.DemoOrganizationName,
            Status: databaseStatus == "Unreachable" ? "Degraded" : "Healthy",
            Environment: _environment.EnvironmentName,
            DatabaseStatus: databaseStatus,
            JwtSecretConfigured: jwtSecretConfigured,
            TimestampUtc: DateTime.UtcNow,
            Version: version);
    }

    private async Task<string> CheckDatabaseAsync(CancellationToken cancellationToken)
    {
        var connectionString = _configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return "NotConfigured";
        }

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));
            var canConnect = await _dbContext.Database.CanConnectAsync(timeoutCts.Token);
            return canConnect ? "Connected" : "Unreachable";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Database connectivity check failed.");
            return "Unreachable";
        }
    }
}
