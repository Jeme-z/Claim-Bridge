using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Application.Customers;
using ClaimBridge.Domain.Enums;
using FluentValidation;

namespace ClaimBridge.Application.Policies;

public sealed record PolicyListItemDto(
    int Id,
    string PolicyNumber,
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    PolicyCategory Category,
    string PlanName,
    decimal CoverageAmount,
    decimal PremiumAmount,
    DateTime StartDate,
    DateTime ExpiryDate,
    PolicyStatus Status,
    int ClaimCount);

public sealed record PolicyDetailDto(
    int Id,
    string PolicyNumber,
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    string CustomerEmail,
    PolicyCategory Category,
    string PlanName,
    decimal CoverageAmount,
    decimal PremiumAmount,
    DateTime StartDate,
    DateTime ExpiryDate,
    PolicyStatus Status,
    string RowVersion,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<CustomerClaimSummaryDto> Claims);

public sealed record CreatePolicyRequest(
    int CustomerId,
    PolicyCategory Category,
    string PlanName,
    decimal CoverageAmount,
    decimal PremiumAmount,
    DateTime StartDate,
    DateTime ExpiryDate);

public sealed record UpdatePolicyRequest(
    string PlanName,
    decimal CoverageAmount,
    decimal PremiumAmount,
    DateTime StartDate,
    DateTime ExpiryDate,
    string RowVersion);

public sealed record UpdatePolicyStatusRequest(
    PolicyStatus Status,
    string RowVersion);

public interface IPolicyService
{
    Task<PagedResult<PolicyListItemDto>> SearchAsync(
        string? search,
        PolicyCategory? category,
        PolicyStatus? status,
        int? customerId,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<PolicyDetailDto> GetByIdAsync(int id, CancellationToken ct = default);

    Task<PolicyDetailDto> CreateAsync(
        CreatePolicyRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<PolicyDetailDto> UpdateAsync(
        int id,
        UpdatePolicyRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<PolicyDetailDto> UpdateStatusAsync(
        int id,
        UpdatePolicyStatusRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);
}

public sealed class CreatePolicyRequestValidator : AbstractValidator<CreatePolicyRequest>
{
    public CreatePolicyRequestValidator()
    {
        RuleFor(x => x.CustomerId).GreaterThan(0);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.PlanName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.CoverageAmount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.PremiumAmount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.ExpiryDate).GreaterThan(x => x.StartDate)
            .WithMessage("Policy expiry date must be after the start date.");
    }
}

public sealed class UpdatePolicyRequestValidator : AbstractValidator<UpdatePolicyRequest>
{
    public UpdatePolicyRequestValidator()
    {
        RuleFor(x => x.PlanName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.CoverageAmount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.PremiumAmount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.ExpiryDate).GreaterThan(x => x.StartDate)
            .WithMessage("Policy expiry date must be after the start date.");
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class UpdatePolicyStatusRequestValidator : AbstractValidator<UpdatePolicyStatusRequest>
{
    public UpdatePolicyStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}
