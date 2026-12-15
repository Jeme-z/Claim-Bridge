using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ClaimBridge.Application.Common.Options;
using ClaimBridge.Infrastructure.Auth;
using ClaimBridge.Infrastructure.Identity;
using Microsoft.Extensions.Options;

namespace ClaimBridge.UnitTests.Auth;

public sealed class JwtTokenServiceTests
{
    private static JwtOptions CreateValidOptions() => new()
    {
        Issuer = "ClaimBridge.Api",
        Audience = "ClaimBridge.Client",
        Secret = "UnitTest_Secret_Key_At_Least_32_Characters_Long_12345",
        AccessTokenExpirationMinutes = 15,
        RefreshTokenExpirationDays = 7
    };

    [Fact]
    public void GenerateAccessToken_ShouldContainUserRolesAndPermissionsClaims()
    {
        var service = new JwtTokenService(Options.Create(CreateValidOptions()));
        var user = new ApplicationUser
        {
            Id = 42,
            Email = "claims@abcassurance.local",
            FullName = "Siddharth Rao",
            EmployeeCode = "EMP-1003",
            DepartmentId = 1,
            IsActive = true
        };

        var result = service.GenerateAccessToken(
            user,
            ["ClaimsExecutive"],
            ["claims.read", "claims.write", "claims.read"]);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);

        Assert.Equal("ClaimBridge.Api", jwt.Issuer);
        Assert.Contains("ClaimBridge.Client", jwt.Audiences);
        Assert.Equal("42", jwt.Subject);
        Assert.Equal("claims@abcassurance.local", jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.Email).Value);
        Assert.Equal("EMP-1003", jwt.Claims.First(c => c.Type == "emp_code").Value);
        Assert.Contains(jwt.Claims, c => c.Type == ClaimTypes.Role && c.Value == "ClaimsExecutive");
        Assert.Equal(2, jwt.Claims.Count(c => c.Type == "permission"));
    }

    [Fact]
    public void GenerateAccessToken_WithShortSecret_ShouldThrowInvalidOperationException()
    {
        var invalid = new JwtOptions { Secret = "too-short" };
        var service = new JwtTokenService(Options.Create(invalid));
        var user = new ApplicationUser { Id = 1, Email = "a@b.com", FullName = "Test", EmployeeCode = "EMP-1" };

        Assert.Throws<InvalidOperationException>(() =>
            service.GenerateAccessToken(user, ["ClaimsExecutive"], []));
    }

    [Fact]
    public void RefreshTokens_ShouldGenerateUniqueTokensAndDeterministicSha256Hashes()
    {
        var service = new JwtTokenService(Options.Create(CreateValidOptions()));
        var token1 = service.GenerateRefreshToken();
        var token2 = service.GenerateRefreshToken();

        Assert.NotEqual(token1, token2);
        Assert.DoesNotContain("+", token1);
        Assert.DoesNotContain("/", token1);

        var hash1a = service.HashRefreshToken(token1);
        var hash1b = service.HashRefreshToken(token1);
        Assert.Equal(64, hash1a.Length);
        Assert.Equal(hash1a, hash1b);
    }
}
