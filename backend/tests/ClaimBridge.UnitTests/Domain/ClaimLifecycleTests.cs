using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Domain.Workflows;

namespace ClaimBridge.UnitTests.Domain;

public sealed class ClaimLifecycleTests
{
    [Theory]
    [InlineData(ClaimStatus.Draft, ClaimStatus.Submitted)]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.AwaitingDocuments)]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.AwaitingDocuments, ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.VerificationPending)]
    [InlineData(ClaimStatus.VerificationPending, ClaimStatus.ApprovalPending)]
    [InlineData(ClaimStatus.ApprovalPending, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.ApprovalPending, ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.ApprovalPending, ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.Approved, ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Rejected, ClaimStatus.Closed)]
    public void EnsureTransitionAllowed_ValidTransitions_ShouldSucceed(ClaimStatus from, ClaimStatus to)
    {
        var ex = Record.Exception(() => ClaimLifecycle.EnsureTransitionAllowed(from, to));
        Assert.Null(ex);
    }

    [Theory]
    [InlineData(ClaimStatus.Draft, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.Draft, ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Approved, ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.Rejected, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.Closed, ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.Closed, ClaimStatus.Draft)]
    public void EnsureTransitionAllowed_InvalidTransitions_ShouldThrowBusinessRuleException(
        ClaimStatus from,
        ClaimStatus to)
    {
        var ex = Assert.Throws<BusinessRuleException>(() => ClaimLifecycle.EnsureTransitionAllowed(from, to));
        Assert.Equal("invalid_claim_transition", ex.ErrorCode);
        Assert.Equal(422, ex.StatusCode);
    }
}
