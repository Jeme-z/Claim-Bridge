using ClaimBridge.Application.Approvals;
using ClaimBridge.Domain.Enums;

namespace ClaimBridge.UnitTests.Approvals;

public sealed class ApprovalValidatorTests
{
    [Fact]
    public void DecideValidator_ShouldRequireReasonAndValidAmountForApproved()
    {
        var validator = new SubmitApprovalDecisionRequestValidator();

        var missingReason = new SubmitApprovalDecisionRequest(
            ApprovalDecision.Approved, 25000m, "no", "AAAA");
        var res1 = validator.Validate(missingReason);
        Assert.False(res1.IsValid);
        Assert.Contains(res1.Errors, e => e.PropertyName == nameof(SubmitApprovalDecisionRequest.MandatoryReason));

        var missingAmount = new SubmitApprovalDecisionRequest(
            ApprovalDecision.Approved, null, "Valid reason for approval", "AAAA");
        var res2 = validator.Validate(missingAmount);
        Assert.False(res2.IsValid);
        Assert.Contains(res2.Errors, e => e.PropertyName == nameof(SubmitApprovalDecisionRequest.DecisionAmount));

        var rejectedWithAmount = new SubmitApprovalDecisionRequest(
            ApprovalDecision.Rejected, 5000m, "Policy exclusion applies", "AAAA");
        var res3 = validator.Validate(rejectedWithAmount);
        Assert.False(res3.IsValid);
        Assert.Contains(res3.Errors, e => e.PropertyName == nameof(SubmitApprovalDecisionRequest.DecisionAmount));
    }

    [Fact]
    public void DecideValidator_ValidApprovedAndRejected_ShouldPass()
    {
        var validator = new SubmitApprovalDecisionRequestValidator();

        var validApprove = new SubmitApprovalDecisionRequest(
            ApprovalDecision.Approved, 18500.50m, "Bills verified against policy limit", "AAAA");
        var validReject = new SubmitApprovalDecisionRequest(
            ApprovalDecision.Rejected, null, "Incident predates policy inception", "AAAA");

        Assert.True(validator.Validate(validApprove).IsValid);
        Assert.True(validator.Validate(validReject).IsValid);
    }
}
