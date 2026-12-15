using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Enums;
using FluentValidation;

namespace ClaimBridge.Application.Approvals;

public sealed record PendingApprovalClaimDto(
    int ClaimId,
    string ClaimNumber,
    int CustomerId,
    string CustomerName,
    string PolicyNumber,
    PolicyCategory PolicyCategory,
    decimal PolicyCoverageAmount,
    string Title,
    decimal ClaimedAmount,
    ClaimPriority Priority,
    DateTime? SubmittedAt,
    int? AssignedReviewerUserId,
    string? AssignedReviewerName,
    int VerifiedDocumentCount,
    int TotalDocumentCount,
    string RowVersion);

public sealed record ApprovalHistoryItemDto(
    int Id,
    int ClaimId,
    string ClaimNumber,
    string CustomerName,
    int ReviewerUserId,
    string ReviewerName,
    ApprovalDecision Decision,
    decimal? DecisionAmount,
    string MandatoryReason,
    DateTime DecidedAt);

public sealed record AssignApprovalReviewerRequest(
    int? ReviewerUserId,
    string RowVersion);

public sealed record SubmitApprovalDecisionRequest(
    ApprovalDecision Decision,
    decimal? DecisionAmount,
    string MandatoryReason,
    string RowVersion);

public interface IApprovalService
{
    Task<PagedResult<PendingApprovalClaimDto>> GetPendingQueueAsync(
        string? search,
        ClaimPriority? priority,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<PagedResult<ApprovalHistoryItemDto>> GetHistoryAsync(
        string? search,
        ApprovalDecision? decision,
        int? claimId,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<IReadOnlyList<AssigneeOptionDto>> GetEligibleReviewersAsync(CancellationToken ct = default);

    Task<PendingApprovalClaimDto> AssignReviewerAsync(
        int claimId,
        AssignApprovalReviewerRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<ApprovalHistoryItemDto> DecideAsync(
        int claimId,
        SubmitApprovalDecisionRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);
}

public sealed class AssignApprovalReviewerRequestValidator : AbstractValidator<AssignApprovalReviewerRequest>
{
    public AssignApprovalReviewerRequestValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class SubmitApprovalDecisionRequestValidator : AbstractValidator<SubmitApprovalDecisionRequest>
{
    public SubmitApprovalDecisionRequestValidator()
    {
        RuleFor(x => x.Decision).IsInEnum();
        RuleFor(x => x.MandatoryReason)
            .NotEmpty()
            .MinimumLength(5)
            .MaximumLength(1000);
        RuleFor(x => x.RowVersion).NotEmpty();

        When(x => x.Decision == ApprovalDecision.Approved, () =>
        {
            RuleFor(x => x.DecisionAmount)
                .NotNull()
                .GreaterThan(0)
                .PrecisionScale(18, 2, true);
        });

        When(x => x.Decision != ApprovalDecision.Approved, () =>
        {
            RuleFor(x => x.DecisionAmount)
                .Must(a => a is null or 0m)
                .WithMessage("Decision amount can only be specified when approving a claim.");
        });
    }
}
