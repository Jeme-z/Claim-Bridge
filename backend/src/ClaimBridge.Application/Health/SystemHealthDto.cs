namespace ClaimBridge.Application.Health;

public sealed record SystemHealthDto(
    string Service,
    string Organization,
    string Status,
    string Environment,
    string DatabaseStatus,
    bool JwtSecretConfigured,
    DateTime TimestampUtc,
    string Version);

public interface IHealthStatusService
{
    Task<SystemHealthDto> GetHealthAsync(CancellationToken cancellationToken = default);
}
