using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Enums;
using FluentValidation;

namespace ClaimBridge.Application.Customers;

public sealed record CustomerListItemDto(
    int Id,
    string CustomerCode,
    string FullName,
    string Email,
    string Phone,
    string? City,
    string? State,
    CustomerStatus Status,
    KycStatus KycStatus,
    int PolicyCount,
    int ClaimCount,
    DateTime CreatedAt);

public sealed record CustomerPolicySummaryDto(
    int Id,
    string PolicyNumber,
    PolicyCategory Category,
    string PlanName,
    decimal CoverageAmount,
    decimal PremiumAmount,
    DateTime StartDate,
    DateTime ExpiryDate,
    PolicyStatus Status);

public sealed record CustomerClaimSummaryDto(
    int Id,
    string ClaimNumber,
    string PolicyNumber,
    string Title,
    decimal ClaimedAmount,
    decimal? ApprovedAmount,
    ClaimPriority Priority,
    ClaimStatus Status,
    DateTime CreatedAt);

public sealed record CustomerDetailDto(
    int Id,
    string CustomerCode,
    string FullName,
    string Email,
    string Phone,
    string? AddressLine,
    string? City,
    string? State,
    string? PostalCode,
    CustomerStatus Status,
    KycStatus KycStatus,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<CustomerPolicySummaryDto> Policies,
    IReadOnlyList<CustomerClaimSummaryDto> Claims);

public sealed record CreateCustomerRequest(
    string FullName,
    string Email,
    string Phone,
    string? AddressLine,
    string? City,
    string? State,
    string? PostalCode);

public sealed record UpdateCustomerRequest(
    string FullName,
    string Email,
    string Phone,
    string? AddressLine,
    string? City,
    string? State,
    string? PostalCode);

public sealed record UpdateCustomerStatusRequest(
    CustomerStatus Status,
    KycStatus KycStatus);

public interface ICustomerService
{
    Task<PagedResult<CustomerListItemDto>> SearchAsync(
        string? search,
        CustomerStatus? status,
        KycStatus? kycStatus,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<CustomerDetailDto> GetByIdAsync(int id, CancellationToken ct = default);

    Task<CustomerDetailDto> CreateAsync(
        CreateCustomerRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<CustomerDetailDto> UpdateAsync(
        int id,
        UpdateCustomerRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<CustomerDetailDto> UpdateStatusAsync(
        int id,
        UpdateCustomerStatusRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);
}

public sealed class CreateCustomerRequestValidator : AbstractValidator<CreateCustomerRequest>
{
    public CreateCustomerRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(32);
        RuleFor(x => x.AddressLine).MaximumLength(250);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.State).MaximumLength(100);
        RuleFor(x => x.PostalCode).MaximumLength(20);
    }
}

public sealed class UpdateCustomerRequestValidator : AbstractValidator<UpdateCustomerRequest>
{
    public UpdateCustomerRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(32);
        RuleFor(x => x.AddressLine).MaximumLength(250);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.State).MaximumLength(100);
        RuleFor(x => x.PostalCode).MaximumLength(20);
    }
}

public sealed class UpdateCustomerStatusRequestValidator : AbstractValidator<UpdateCustomerStatusRequest>
{
    public UpdateCustomerStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.KycStatus).IsInEnum();
    }
}
