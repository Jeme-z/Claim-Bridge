using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Enums;

namespace ClaimBridge.Domain.Workflows;

public static class ClaimLifecycle
{
    private static readonly IReadOnlyDictionary<ClaimStatus, IReadOnlySet<ClaimStatus>> AllowedTransitions =
        new Dictionary<ClaimStatus, IReadOnlySet<ClaimStatus>>
        {
            [ClaimStatus.Draft] = new HashSet<ClaimStatus> { ClaimStatus.Submitted },
            [ClaimStatus.Submitted] = new HashSet<ClaimStatus> { ClaimStatus.AwaitingDocuments, ClaimStatus.UnderReview },
            [ClaimStatus.AwaitingDocuments] = new HashSet<ClaimStatus> { ClaimStatus.UnderReview, ClaimStatus.VerificationPending },
            [ClaimStatus.UnderReview] = new HashSet<ClaimStatus> { ClaimStatus.AwaitingDocuments, ClaimStatus.VerificationPending },
            [ClaimStatus.VerificationPending] = new HashSet<ClaimStatus> { ClaimStatus.AwaitingDocuments, ClaimStatus.ApprovalPending },
            [ClaimStatus.ApprovalPending] = new HashSet<ClaimStatus> { ClaimStatus.UnderReview, ClaimStatus.Approved, ClaimStatus.Rejected },
            [ClaimStatus.Approved] = new HashSet<ClaimStatus> { ClaimStatus.Closed },
            [ClaimStatus.Rejected] = new HashSet<ClaimStatus> { ClaimStatus.Closed },
            [ClaimStatus.Closed] = new HashSet<ClaimStatus>()
        };

    public static bool CanTransition(ClaimStatus from, ClaimStatus to) =>
        AllowedTransitions.TryGetValue(from, out var nextStates) && nextStates.Contains(to);

    public static void EnsureTransitionAllowed(ClaimStatus from, ClaimStatus to)
    {
        if (!CanTransition(from, to))
        {
            throw new BusinessRuleException(
                $"Claim status transition from '{from}' to '{to}' is not permitted.",
                "invalid_claim_transition");
        }
    }

    public static IReadOnlyCollection<ClaimStatus> GetAllowedNextStates(ClaimStatus from) =>
        AllowedTransitions.TryGetValue(from, out var nextStates)
            ? nextStates
            : Array.Empty<ClaimStatus>();
}
