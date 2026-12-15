using ClaimBridge.Application.Claims;
using ClaimBridge.Domain.Enums;

namespace ClaimBridge.UnitTests.Claims;

public sealed class ClaimValidatorTests
{
    [Fact]
    public void CreateClaimValidator_ShouldRejectZeroAmountAndEmptyTitle()
    {
        var validator = new CreateClaimRequestValidator();
        var req = new CreateClaimRequest(1, 2, "", "Valid description text", DateTime.UtcNow.Date, 0m, ClaimPriority.High);

        var result = validator.Validate(req);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateClaimRequest.Title));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateClaimRequest.ClaimedAmount));
    }

    [Fact]
    public void CreateClaimValidator_ShouldRejectMoreThanTwoDecimalPlaces()
    {
        var validator = new CreateClaimRequestValidator();
        var req = new CreateClaimRequest(
            1, 2, "Hospitalization Claim", "In-patient surgical expenses",
            DateTime.UtcNow.Date, 12500.456m, ClaimPriority.Medium);

        var result = validator.Validate(req);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateClaimRequest.ClaimedAmount));
    }
}
