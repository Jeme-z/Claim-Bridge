using ClaimBridge.Application.Cases;
using ClaimBridge.Domain.Enums;

namespace ClaimBridge.UnitTests.Cases;

public sealed class CaseValidatorTests
{
    [Fact]
    public void EscalateCaseValidator_ShouldRequireReasonAndTargetUser()
    {
        var validator = new EscalateCaseRequestValidator();
        var req = new EscalateCaseRequest(0, "", "AAAA");

        var result = validator.Validate(req);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(EscalateCaseRequest.EscalatedToUserId));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(EscalateCaseRequest.Reason));
    }

    [Fact]
    public void CreateCaseValidator_ShouldRequireTitleAndCategory()
    {
        var validator = new CreateCaseRequestValidator();
        var req = new CreateCaseRequest(null, null, "", null, "", CasePriority.Medium, null, null);

        var result = validator.Validate(req);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCaseRequest.Title));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCaseRequest.Category));
    }
}
