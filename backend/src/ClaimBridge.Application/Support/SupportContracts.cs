using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Enums;
using FluentValidation;

namespace ClaimBridge.Application.Support;

public sealed record SupportTicketListItemDto(
    int Id,
    string TicketNumber,
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    int? ClaimId,
    string? ClaimNumber,
    TicketCategory Category,
    TicketPriority Priority,
    TicketStatus Status,
    string Subject,
    int? AssignedToUserId,
    string? AssignedToName,
    DateTime CreatedAt,
    DateTime? ResolvedAt);

public sealed record TicketMessageDto(
    int Id,
    int? AuthorUserId,
    string AuthorName,
    TicketSenderType SenderType,
    bool IsInternal,
    string MessageBody,
    DateTime CreatedAt);

public sealed record SupportTicketDetailDto(
    int Id,
    string TicketNumber,
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    string CustomerEmail,
    int? ClaimId,
    string? ClaimNumber,
    TicketCategory Category,
    TicketPriority Priority,
    TicketStatus Status,
    int? AssignedToUserId,
    string? AssignedToName,
    string Subject,
    string Description,
    string? ResolutionNotes,
    string RowVersion,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ResolvedAt,
    IReadOnlyList<TicketMessageDto> Messages);

public sealed record CreateSupportTicketRequest(
    int CustomerId,
    int? ClaimId,
    TicketCategory Category,
    TicketPriority Priority,
    string Subject,
    string Description,
    int? AssignedToUserId);

public sealed record AssignSupportTicketRequest(
    int? AssignedToUserId,
    string RowVersion);

public sealed record UpdateSupportTicketStatusRequest(
    TicketStatus Status,
    string? ResolutionNotes,
    string RowVersion);

public sealed record AddTicketMessageRequest(
    TicketSenderType SenderType,
    bool IsInternal,
    string MessageBody);

public interface ISupportService
{
    Task<PagedResult<SupportTicketListItemDto>> SearchAsync(
        string? search,
        TicketCategory? category,
        TicketPriority? priority,
        TicketStatus? status,
        int? assignedToUserId,
        int? customerId,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<SupportTicketDetailDto> GetByIdAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<AssigneeOptionDto>> GetAssigneesAsync(CancellationToken ct = default);

    Task<SupportTicketDetailDto> CreateAsync(
        CreateSupportTicketRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<SupportTicketDetailDto> AssignAsync(
        int id,
        AssignSupportTicketRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<SupportTicketDetailDto> UpdateStatusAsync(
        int id,
        UpdateSupportTicketStatusRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<SupportTicketDetailDto> AddMessageAsync(
        int id,
        AddTicketMessageRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);
}

public sealed class CreateSupportTicketRequestValidator : AbstractValidator<CreateSupportTicketRequest>
{
    public CreateSupportTicketRequestValidator()
    {
        RuleFor(x => x.CustomerId).GreaterThan(0);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
    }
}

public sealed class AssignSupportTicketRequestValidator : AbstractValidator<AssignSupportTicketRequest>
{
    public AssignSupportTicketRequestValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class UpdateSupportTicketStatusRequestValidator : AbstractValidator<UpdateSupportTicketStatusRequest>
{
    public UpdateSupportTicketStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.ResolutionNotes).MaximumLength(2000);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class AddTicketMessageRequestValidator : AbstractValidator<AddTicketMessageRequest>
{
    public AddTicketMessageRequestValidator()
    {
        RuleFor(x => x.SenderType).IsInEnum();
        RuleFor(x => x.MessageBody).NotEmpty().MaximumLength(2000);
        RuleFor(x => x)
            .Must(x => !(x.SenderType == TicketSenderType.CustomerSimulated && x.IsInternal))
            .WithMessage("Simulated customer messages cannot be marked as internal staff notes.");
    }
}
