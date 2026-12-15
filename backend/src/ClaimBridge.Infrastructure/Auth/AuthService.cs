using ClaimBridge.Application.Auth;
using ClaimBridge.Application.Common.Options;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Infrastructure.Identity;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ClaimBridge.Infrastructure.Auth;

public sealed class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ClaimBridgeDbContext _dbContext;
    private readonly JwtTokenService _jwtTokenService;
    private readonly IOptions<JwtOptions> _jwtOptions;
    private readonly IHostEnvironment _environment;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ClaimBridgeDbContext dbContext,
        JwtTokenService jwtTokenService,
        IOptions<JwtOptions> jwtOptions,
        IHostEnvironment environment,
        IMemoryCache cache,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _dbContext = dbContext;
        _jwtTokenService = jwtTokenService;
        _jwtOptions = jwtOptions;
        _environment = environment;
        _cache = cache;
        _logger = logger;
    }

    public async Task<AuthIssueResult> LoginAsync(
        LoginRequest request,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default)
    {
        var normalizedEmail = request.Email.Trim();
        var user = await _userManager.Users
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

        if (user is null)
        {
            await RecordAuditAsync(null, normalizedEmail, "UserLoginFailed", "User", "unknown", ipAddress, ct);
            throw new UnauthorizedDomainException("Invalid email or password.", "invalid_credentials");
        }

        var signInResult = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (signInResult.IsLockedOut)
        {
            await RecordAuditAsync(user.Id, user.Email, "UserLoginLockedOut", "User", user.Id.ToString(), ipAddress, ct);
            throw new UnauthorizedDomainException("Account is temporarily locked due to failed login attempts.", "account_locked");
        }

        if (!signInResult.Succeeded)
        {
            await RecordAuditAsync(user.Id, user.Email, "UserLoginFailed", "User", user.Id.ToString(), ipAddress, ct);
            throw new UnauthorizedDomainException("Invalid email or password.", "invalid_credentials");
        }

        if (!user.IsActive)
        {
            await RecordAuditAsync(user.Id, user.Email, "UserLoginBlockedInactive", "User", user.Id.ToString(), ipAddress, ct);
            throw new ForbiddenException("This employee account is deactivated. Contact System Administrator.", "account_deactivated");
        }

        user.LastLoginAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);
        _cache.Set(UserActiveCacheKey(user.Id), true, TimeSpan.FromSeconds(30));

        var issueResult = await IssueTokensAndSessionAsync(user, ipAddress, userAgent, ct);
        await RecordAuditAsync(user.Id, user.Email, "UserLoginSucceeded", "User", user.Id.ToString(), ipAddress, ct);
        return issueResult;
    }

    public async Task<AuthIssueResult> RefreshAsync(
        string refreshToken,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new UnauthorizedDomainException("Refresh token is missing.", "missing_refresh_token");
        }

        var tokenHash = _jwtTokenService.HashRefreshToken(refreshToken);
        var session = await _dbContext.UserSessions
            .FirstOrDefaultAsync(s => s.RefreshTokenHash == tokenHash, ct);

        if (session is null)
        {
            throw new UnauthorizedDomainException("Invalid refresh session.", "invalid_refresh_token");
        }

        var now = DateTime.UtcNow;

        if (session.RevokedAt is not null)
        {
            // Token reuse detected: revoke every active session belonging to this user.
            await RevokeAllActiveUserSessionsInternalAsync(session.UserId, now, ct);
            await RecordAuditAsync(session.UserId, null, "RefreshTokenReuseDetected", "UserSession", session.Id.ToString(), ipAddress, ct);
            await _dbContext.SaveChangesAsync(ct);
            throw new UnauthorizedDomainException("Session invalidated due to refresh token reuse.", "refresh_token_reused");
        }

        if (session.ExpiresAt <= now)
        {
            throw new UnauthorizedDomainException("Refresh session has expired.", "refresh_token_expired");
        }

        var user = await _userManager.Users
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Id == session.UserId, ct);

        if (user is null || !user.IsActive)
        {
            session.RevokedAt = now;
            await _dbContext.SaveChangesAsync(ct);
            throw new UnauthorizedDomainException("User account is inactive.", "account_deactivated");
        }

        var newRefreshToken = _jwtTokenService.GenerateRefreshToken();
        var newRefreshHash = _jwtTokenService.HashRefreshToken(newRefreshToken);

        session.RevokedAt = now;
        session.ReplacedByTokenHash = newRefreshHash;

        var profile = await BuildUserProfileAsync(user, ct);
        var accessToken = _jwtTokenService.GenerateAccessToken(user, profile.Roles, profile.Permissions);
        var refreshExpiry = now.AddDays(_jwtOptions.Value.RefreshTokenExpirationDays > 0
            ? _jwtOptions.Value.RefreshTokenExpirationDays
            : 7);

        _dbContext.UserSessions.Add(new UserSession
        {
            UserId = user.Id,
            RefreshTokenHash = newRefreshHash,
            Jti = accessToken.Jti,
            IpAddress = ipAddress,
            UserAgent = TruncateUserAgent(userAgent),
            CreatedAt = now,
            ExpiresAt = refreshExpiry
        });

        await _dbContext.SaveChangesAsync(ct);

        return new AuthIssueResult(
            new AuthTokenResponse(accessToken.Token, accessToken.ExpiresAtUtc, profile),
            newRefreshToken,
            refreshExpiry);
    }

    public async Task LogoutAsync(
        string? refreshToken,
        int? currentUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var tokenHash = _jwtTokenService.HashRefreshToken(refreshToken);
            var session = await _dbContext.UserSessions
                .FirstOrDefaultAsync(s => s.RefreshTokenHash == tokenHash && s.RevokedAt == null, ct);

            if (session is not null)
            {
                session.RevokedAt = DateTime.UtcNow;
                await RecordAuditAsync(session.UserId, null, "UserLoggedOut", "UserSession", session.Id.ToString(), ipAddress, ct);
                await _dbContext.SaveChangesAsync(ct);
                return;
            }
        }

        if (currentUserId.HasValue)
        {
            await RecordAuditAsync(currentUserId.Value, null, "UserLoggedOut", "User", currentUserId.Value.ToString(), ipAddress, ct);
            await _dbContext.SaveChangesAsync(ct);
        }
    }

    public async Task<UserProfileDto> GetProfileAsync(int userId, CancellationToken ct = default)
    {
        var user = await _userManager.Users
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User account not found.", "user_not_found");

        return await BuildUserProfileAsync(user, ct);
    }

    public async Task<IReadOnlyList<UserSessionDto>> GetSessionsAsync(int userId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var sessions = await _dbContext.UserSessions
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedAt)
            .Take(20)
            .ToListAsync(ct);

        return sessions
            .Select(s => new UserSessionDto(
                s.Id,
                s.Jti,
                s.IpAddress,
                s.UserAgent,
                s.CreatedAt,
                s.ExpiresAt,
                s.RevokedAt,
                s.IsActive(now)))
            .ToList();
    }

    public async Task RevokeSessionAsync(int userId, int sessionId, string? ipAddress, CancellationToken ct = default)
    {
        var session = await _dbContext.UserSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct)
            ?? throw new NotFoundException("Session not found.", "session_not_found");

        if (session.RevokedAt is null)
        {
            session.RevokedAt = DateTime.UtcNow;
            await RecordAuditAsync(userId, null, "SessionRevoked", "UserSession", session.Id.ToString(), ipAddress, ct);
            await _dbContext.SaveChangesAsync(ct);
        }
    }

    public async Task<ForgotPasswordResponse> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        const string genericMessage = "If an active account matches that email, password reset instructions have been generated.";
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());

        if (user is null || !user.IsActive)
        {
            return new ForgotPasswordResponse(genericMessage);
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        await RecordAuditAsync(user.Id, user.Email, "PasswordResetRequested", "User", user.Id.ToString(), ipAddress, ct);
        await _dbContext.SaveChangesAsync(ct);

        _logger.LogInformation("Generated password reset token for employee {EmployeeCode}", user.EmployeeCode);

        // Only expose reset token directly in Development for local/simulator testing without SMTP.
        return new ForgotPasswordResponse(
            genericMessage,
            _environment.IsDevelopment() ? token : null);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, string? ipAddress, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim())
            ?? throw new BusinessRuleException("Invalid password reset request.", "invalid_password_reset");

        var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new BusinessRuleException(errors, "password_reset_failed");
        }

        await RevokeAllActiveUserSessionsInternalAsync(user.Id, DateTime.UtcNow, ct);
        await RecordAuditAsync(user.Id, user.Email, "PasswordResetCompleted", "User", user.Id.ToString(), ipAddress, ct);
        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task ChangePasswordAsync(
        int userId,
        ChangePasswordRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User account not found.", "user_not_found");

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new BusinessRuleException(errors, "password_change_failed");
        }

        await RevokeAllActiveUserSessionsInternalAsync(user.Id, DateTime.UtcNow, ct);
        await RecordAuditAsync(user.Id, user.Email, "PasswordChanged", "User", user.Id.ToString(), ipAddress, ct);
        await _dbContext.SaveChangesAsync(ct);
    }

    public static string UserActiveCacheKey(int userId) => $"user_active:{userId}";

    private async Task<AuthIssueResult> IssueTokensAndSessionAsync(
        ApplicationUser user,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct)
    {
        var profile = await BuildUserProfileAsync(user, ct);
        var accessToken = _jwtTokenService.GenerateAccessToken(user, profile.Roles, profile.Permissions);
        var refreshToken = _jwtTokenService.GenerateRefreshToken();
        var refreshHash = _jwtTokenService.HashRefreshToken(refreshToken);
        var now = DateTime.UtcNow;
        var refreshExpiry = now.AddDays(_jwtOptions.Value.RefreshTokenExpirationDays > 0
            ? _jwtOptions.Value.RefreshTokenExpirationDays
            : 7);

        _dbContext.UserSessions.Add(new UserSession
        {
            UserId = user.Id,
            RefreshTokenHash = refreshHash,
            Jti = accessToken.Jti,
            IpAddress = ipAddress,
            UserAgent = TruncateUserAgent(userAgent),
            CreatedAt = now,
            ExpiresAt = refreshExpiry
        });

        await _dbContext.SaveChangesAsync(ct);

        return new AuthIssueResult(
            new AuthTokenResponse(accessToken.Token, accessToken.ExpiresAtUtc, profile),
            refreshToken,
            refreshExpiry);
    }

    private async Task<UserProfileDto> BuildUserProfileAsync(ApplicationUser user, CancellationToken ct)
    {
        var roleNames = (await _userManager.GetRolesAsync(user)).ToList();

        var permissions = await (
            from role in _dbContext.Roles
            join rp in _dbContext.RolePermissions on role.Id equals rp.RoleId
            where roleNames.Contains(role.Name!)
            select rp.PermissionKey)
            .Distinct()
            .OrderBy(p => p)
            .ToListAsync(ct);

        return new UserProfileDto(
            user.Id,
            user.EmployeeCode,
            user.FullName,
            user.Email ?? string.Empty,
            user.JobTitle,
            user.DepartmentId,
            user.Department?.Name,
            user.IsActive,
            roleNames,
            permissions);
    }

    private async Task RevokeAllActiveUserSessionsInternalAsync(int userId, DateTime now, CancellationToken ct)
    {
        var activeSessions = await _dbContext.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var s in activeSessions)
        {
            s.RevokedAt = now;
        }
    }

    private Task RecordAuditAsync(
        int? userId,
        string? email,
        string action,
        string entityType,
        string entityId,
        string? ipAddress,
        CancellationToken ct)
    {
        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            UserEmail = email,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });
        return Task.CompletedTask;
    }

    private static string? TruncateUserAgent(string? userAgent) =>
        string.IsNullOrWhiteSpace(userAgent)
            ? null
            : userAgent.Length <= 512 ? userAgent : userAgent[..512];
}
