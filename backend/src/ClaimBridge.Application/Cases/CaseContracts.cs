using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Enums;
using FluentValidation;

namespace ClaimBridge.Application.Cases;

public sealed record CaseListItemDto(
    int Id,
    string CaseNumber,
    int? ClaimId,
    string? ClaimNumber,
    int? CustomerId,
    string? CustomerCode,
    string? CustomerName,
    string Title,
    string Category,
    CasePriority Priority,
    CaseStatus Status,
    int? AssignedToUserId,
    string? AssignedToName,
    int? EscalatedToUserId,
    string? EscalatedToName,
    DateTime? DueDate,
    bool IsOverdue,
    DateTime CreatedAt);

public sealed record CaseCommentDto(
    int Id,
    int AuthorUserId,
    string AuthorName,
    bool IsInternal,
    string CommentText,
    DateTime CreatedAt);

public sealed record CaseDetailDto(
    int Id,
    string CaseNumber,
    int? ClaimId,
    string? ClaimNumber,
    int? CustomerId,
    string? CustomerCode,
    string? CustomerName,
    string Title,
    string? Description,
    string Category,
    CasePriority Priority,
    CaseStatus Status,
    int? AssignedToUserId,
    string? AssignedToName,
    int? EscalatedToUserId,
    string? EscalatedToName,
    DateTime? DueDate,
    bool IsOverdue,
    string RowVersion,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<CaseCommentDto> Comments);

public sealed record EmployeeWorkloadDto(
    int UserId,
    string EmployeeCode,
    string FullName,
    string JobTitle,
    int OpenCases,
    int EscalatedCases,
    int OverdueCases,
    int ActiveClaims);

public sealed record CreateCaseRequest(
    int? ClaimId,
    int? CustomerId,
    string Title,
    string? Description,
    string Category,
    CasePriority Priority,
    int? AssignedToUserId,
    DateTime? DueDate);

public sealed record AssignCaseRequest(
    int? AssignedToUserId,
    string RowVersion);

public sealed record UpdateCaseStatusRequest(
    CaseStatus Status,
    string? Comment,
    string RowVersion);

public sealed record EscalateCaseRequest(
    int EscalatedToUserId,
    string Reason,
    string RowVersion);

public sealed record AddCaseCommentRequest(
    string CommentText,
    bool IsInternal = true);

public interface ICaseService
{
    Task<PagedResult<CaseListItemDto>> SearchAsync(
        string? search,
        CaseStatus? status,
        CasePriority? priority,
        int? assignedToUserId,
        int? claimId,
        bool overdueOnly,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<CaseDetailDto> GetByIdAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<EmployeeWorkloadDto>> GetWorkloadAsync(CancellationToken ct = default);

    Task<IReadOnlyList<AssigneeOptionDto>> GetAssigneesAsync(CancellationToken ct = default);

    Task<CaseDetailDto> CreateAsync(
        CreateCaseRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<CaseDetailDto> AssignAsync(
        int id,
        AssignCaseRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<CaseDetailDto> UpdateStatusAsync(
        int id,
        UpdateCaseStatusRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<CaseDetailDto> EscalateAsync(
        int id,
        EscalateCaseRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<CaseDetailDto> AddCommentAsync(
        int id,
        AddCaseCommentRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);
}

public sealed class CreateCaseRequestValidator : AbstractValidator<CreateCaseRequest>
{
    public CreateCaseRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class AssignCaseRequestValidator : AbstractValidator<AssignCaseRequest>
{
    public AssignCaseRequestValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class UpdateCaseStatusRequestValidator : AbstractValidator<UpdateCaseStatusRequest>
{
    public UpdateCaseStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Comment).MaximumLength(1000);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class EscalateCaseRequestValidator : AbstractValidator<EscalateCaseRequest>
{
    public EscalateCaseRequestValidator()
    {
        RuleFor(x => x.EscalatedToUserId).GreaterThan(0);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class AddCaseCommentRequestValidator : AbstractValidator<AddCaseCommentRequest>
{
    public AddCaseCommentRequestValidator()
    {
        RuleFor(x => x.CommentText).NotEmpty().MaximumLength(2000);
    }
}
