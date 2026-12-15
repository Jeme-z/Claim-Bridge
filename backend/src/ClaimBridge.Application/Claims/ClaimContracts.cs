using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Enums;
using FluentValidation;

namespace ClaimBridge.Application.Claims;

public sealed record ClaimListItemDto(
    int Id,
    string ClaimNumber,
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    int PolicyId,
    string PolicyNumber,
    PolicyCategory PolicyCategory,
    string Title,
    decimal ClaimedAmount,
    decimal? ApprovedAmount,
    ClaimPriority Priority,
    ClaimStatus Status,
    int? AssignedToUserId,
    string? AssignedToName,
    DateTime IncidentDate,
    DateTime? SubmittedAt,
    DateTime CreatedAt);

public sealed record ClaimStatusHistoryDto(
    int Id,
    ClaimStatus FromStatus,
    ClaimStatus ToStatus,
    int ChangedByUserId,
    string ChangedByName,
    string? Reason,
    DateTime ChangedAt);

public sealed record ClaimDetailDto(
    int Id,
    string ClaimNumber,
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    int PolicyId,
    string PolicyNumber,
    PolicyCategory PolicyCategory,
    string PolicyPlanName,
    decimal PolicyCoverageAmount,
    int? AssignedToUserId,
    string? AssignedToName,
    string Title,
    string Description,
    DateTime IncidentDate,
    DateTime? SubmittedAt,
    decimal ClaimedAmount,
    decimal? ApprovedAmount,
    ClaimPriority Priority,
    ClaimStatus Status,
    IReadOnlyList<ClaimStatus> AllowedNextStatuses,
    DateTime? ClosedAt,
    string RowVersion,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<ClaimStatusHistoryDto> StatusHistory);

public sealed record AssigneeOptionDto(
    int Id,
    string EmployeeCode,
    string FullName,
    string JobTitle);

public sealed record CreateClaimRequest(
    int CustomerId,
    int PolicyId,
    string Title,
    string Description,
    DateTime IncidentDate,
    decimal ClaimedAmount,
    ClaimPriority Priority,
    bool SubmitImmediately = true);

public sealed record UpdateClaimRequest(
    string Title,
    string Description,
    DateTime IncidentDate,
    decimal ClaimedAmount,
    ClaimPriority Priority,
    string RowVersion);

public sealed record TransitionClaimStatusRequest(
    ClaimStatus TargetStatus,
    string? Reason,
    string RowVersion);

public sealed record AssignClaimRequest(
    int? AssignedToUserId,
    string RowVersion);

public interface IClaimService
{
    Task<PagedResult<ClaimListItemDto>> SearchAsync(
        string? search,
        ClaimStatus? status,
        ClaimPriority? priority,
        int? assignedToUserId,
        int? customerId,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<ClaimDetailDto> GetByIdAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<AssigneeOptionDto>> GetAssigneesAsync(CancellationToken ct = default);

    Task<ClaimDetailDto> CreateAsync(
        CreateClaimRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<ClaimDetailDto> UpdateAsync(
        int id,
        UpdateClaimRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<ClaimDetailDto> TransitionStatusAsync(
        int id,
        TransitionClaimStatusRequest request,
        int actorUserId,
        bool canApprove,
        string? ipAddress,
        CancellationToken ct = default);

    Task<ClaimDetailDto> AssignAsync(
        int id,
        AssignClaimRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);
}

public sealed class CreateClaimRequestValidator : AbstractValidator<CreateClaimRequest>
{
    public CreateClaimRequestValidator()
    {
        RuleFor(x => x.CustomerId).GreaterThan(0);
        RuleFor(x => x.PolicyId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.ClaimedAmount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class UpdateClaimRequestValidator : AbstractValidator<UpdateClaimRequest>
{
    public UpdateClaimRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.ClaimedAmount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class TransitionClaimStatusRequestValidator : AbstractValidator<TransitionClaimStatusRequest>
{
    public TransitionClaimStatusRequestValidator()
    {
        RuleFor(x => x.TargetStatus).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(500);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class AssignClaimRequestValidator : AbstractValidator<AssignClaimRequest>
{
    public AssignClaimRequestValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}
