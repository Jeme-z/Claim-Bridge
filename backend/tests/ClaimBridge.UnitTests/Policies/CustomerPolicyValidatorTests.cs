using ClaimBridge.Application.Customers;
using ClaimBridge.Application.Policies;
using ClaimBridge.Domain.Enums;

namespace ClaimBridge.UnitTests.Policies;

public sealed class CustomerPolicyValidatorTests
{
    [Fact]
    public void CreatePolicyValidator_ShouldRejectInvalidDateRangeAndExcessiveDecimals()
    {
        var validator = new CreatePolicyRequestValidator();
        var start = new DateTime(2026, 1, 1);

        var badDates = new CreatePolicyRequest(
            1, PolicyCategory.Health, "Family Care", 500000m, 15000m, start, start);
        var dateResult = validator.Validate(badDates);
        Assert.False(dateResult.IsValid);
        Assert.Contains(dateResult.Errors, e => e.PropertyName == nameof(CreatePolicyRequest.ExpiryDate));

        var badDecimals = new CreatePolicyRequest(
            1, PolicyCategory.Motor, "Motor Shield", 500000.123m, 12000m, start, start.AddYears(1));
        var decResult = validator.Validate(badDecimals);
        Assert.False(decResult.IsValid);
        Assert.Contains(decResult.Errors, e => e.PropertyName == nameof(CreatePolicyRequest.CoverageAmount));
    }

    [Fact]
    public void CreateCustomerValidator_ShouldRejectInvalidEmail()
    {
        var validator = new CreateCustomerRequestValidator();
        var request = new CreateCustomerRequest("Riya Sen", "not-an-email", "+91-9999988888", null, null, null, null);

        var result = validator.Validate(request);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCustomerRequest.Email));
    }
}
