using ClaimBridge.Domain.Common;

namespace ClaimBridge.UnitTests.Domain;

public sealed class DomainExceptionTests
{
    [Fact]
    public void NotFoundException_ShouldExpose404StatusAndCode()
    {
        var ex = new NotFoundException("Claim CLM-2026-00001 not found", "claim_not_found");

        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("claim_not_found", ex.ErrorCode);
        Assert.Equal("Claim CLM-2026-00001 not found", ex.Message);
    }

    [Fact]
    public void BusinessRuleException_ShouldExpose422Status()
    {
        var ex = new BusinessRuleException("Invalid claim transition.");

        Assert.Equal(422, ex.StatusCode);
        Assert.Equal("business_rule_violation", ex.ErrorCode);
    }
}
