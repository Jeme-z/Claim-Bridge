using ClaimBridge.Api.Services;
using ClaimBridge.Api.Validation;
using ClaimBridge.Application.Auth;
using ClaimBridge.Application.Common.Options;
using ClaimBridge.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    public const string RefreshCookieName = "claimbridge_refresh";

    private readonly IAuthService _authService;
    private readonly CurrentUserService _currentUser;
    private readonly IHostEnvironment _environment;
    private readonly IOptions<CorsOptions> _corsOptions;

    public AuthController(
        IAuthService authService,
        CurrentUserService currentUser,
        IHostEnvironment environment,
        IOptions<CorsOptions> corsOptions)
    {
        _authService = authService;
        _currentUser = currentUser;
        _environment = environment;
        _corsOptions = corsOptions;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthSensitive")]
    [ProducesResponseType<AuthTokenResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthTokenResponse>> Login(
        [FromBody] LoginRequest request,
        [FromServices] IValidator<LoginRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var result = await _authService.LoginAsync(
            request,
            _currentUser.IpAddress,
            _currentUser.UserAgent,
            ct);

        SetRefreshCookie(result.RefreshToken, result.RefreshTokenExpiresAtUtc);
        return Ok(result.TokenResponse);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthSensitive")]
    [ProducesResponseType<AuthTokenResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthTokenResponse>> Refresh(CancellationToken ct)
    {
        EnsureCsrfProtection();

        var refreshToken = Request.Cookies[RefreshCookieName];
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new UnauthorizedDomainException("Refresh cookie is missing.", "missing_refresh_token");
        }

        var result = await _authService.RefreshAsync(
            refreshToken,
            _currentUser.IpAddress,
            _currentUser.UserAgent,
            ct);

        SetRefreshCookie(result.RefreshToken, result.RefreshTokenExpiresAtUtc);
        return Ok(result.TokenResponse);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        EnsureCsrfProtection();

        var refreshToken = Request.Cookies[RefreshCookieName];
        await _authService.LogoutAsync(refreshToken, _currentUser.UserId, _currentUser.IpAddress, ct);
        ClearRefreshCookie();
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserProfileDto>> Me(CancellationToken ct)
    {
        var profile = await _authService.GetProfileAsync(_currentUser.GetRequiredUserId(), ct);
        return Ok(profile);
    }

    [HttpGet("sessions")]
    [Authorize]
    [ProducesResponseType<IReadOnlyList<UserSessionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserSessionDto>>> GetSessions(CancellationToken ct)
    {
        var sessions = await _authService.GetSessionsAsync(_currentUser.GetRequiredUserId(), ct);
        return Ok(sessions);
    }

    [HttpDelete("sessions/{sessionId:int}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeSession(int sessionId, CancellationToken ct)
    {
        await _authService.RevokeSessionAsync(
            _currentUser.GetRequiredUserId(),
            sessionId,
            _currentUser.IpAddress,
            ct);
        return NoContent();
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthSensitive")]
    [ProducesResponseType<ForgotPasswordResponse>(StatusCodes.Status202Accepted)]
    public async Task<ActionResult<ForgotPasswordResponse>> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        [FromServices] IValidator<ForgotPasswordRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var response = await _authService.ForgotPasswordAsync(request, _currentUser.IpAddress, ct);
        return Accepted(response);
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthSensitive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        [FromServices] IValidator<ResetPasswordRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        await _authService.ResetPasswordAsync(request, _currentUser.IpAddress, ct);
        return NoContent();
    }

    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        [FromServices] IValidator<ChangePasswordRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        await _authService.ChangePasswordAsync(
            _currentUser.GetRequiredUserId(),
            request,
            _currentUser.IpAddress,
            ct);

        ClearRefreshCookie();
        return NoContent();
    }

    private void SetRefreshCookie(string refreshToken, DateTime expiresAtUtc)
    {
        Response.Cookies.Append(RefreshCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = !_environment.IsDevelopment() || Request.IsHttps,
            Path = "/api/auth",
            Expires = new DateTimeOffset(expiresAtUtc)
        });
    }

    private void ClearRefreshCookie()
    {
        Response.Cookies.Delete(RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = !_environment.IsDevelopment() || Request.IsHttps,
            Path = "/api/auth"
        });
    }

    private void EnsureCsrfProtection()
    {
        if (!Request.Headers.TryGetValue("X-Requested-With", out var header) ||
            !string.Equals(header.ToString(), "ClaimBridge", StringComparison.Ordinal))
        {
            throw new ForbiddenException("Missing required CSRF protection header.", "csrf_header_required");
        }

        if (Request.Headers.TryGetValue("Origin", out var originValues))
        {
            var origin = originValues.ToString();
            var allowed = _corsOptions.Value.AllowedOrigins ?? [];
            if (!allowed.Contains(origin, StringComparer.OrdinalIgnoreCase))
            {
                throw new ForbiddenException("Origin is not permitted for cookie-authenticated endpoints.", "invalid_origin");
            }
        }
    }
}
