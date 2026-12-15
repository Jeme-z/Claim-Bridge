namespace ClaimBridge.Application.Auth;

public sealed record AuthIssueResult(
    AuthTokenResponse TokenResponse,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc);

public interface IAuthService
{
    Task<AuthIssueResult> LoginAsync(LoginRequest request, string? ipAddress, string? userAgent, CancellationToken ct = default);
    Task<AuthIssueResult> RefreshAsync(string refreshToken, string? ipAddress, string? userAgent, CancellationToken ct = default);
    Task LogoutAsync(string? refreshToken, int? currentUserId, string? ipAddress, CancellationToken ct = default);
    Task<UserProfileDto> GetProfileAsync(int userId, CancellationToken ct = default);
    Task<IReadOnlyList<UserSessionDto>> GetSessionsAsync(int userId, CancellationToken ct = default);
    Task RevokeSessionAsync(int userId, int sessionId, string? ipAddress, CancellationToken ct = default);
    Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, string? ipAddress, CancellationToken ct = default);
    Task ResetPasswordAsync(ResetPasswordRequest request, string? ipAddress, CancellationToken ct = default);
    Task ChangePasswordAsync(int userId, ChangePasswordRequest request, string? ipAddress, CancellationToken ct = default);
}

public interface ICurrentUserService
{
    int? UserId { get; }
    string? Email { get; }
    string? IpAddress { get; }
    string? UserAgent { get; }
    bool IsInRole(string role);
    bool HasPermission(string permission);
}
