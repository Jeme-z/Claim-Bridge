using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Enums;
using FluentValidation;

namespace ClaimBridge.Application.Documents;

public sealed record DocumentListItemDto(
    int Id,
    int? ClaimId,
    string? ClaimNumber,
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    DocumentCategory Category,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    DocumentStatus Status,
    int Version,
    int? AssignedVerifierUserId,
    string? AssignedVerifierName,
    DateTime UploadedAt,
    DateTime? VerifiedAt);

public sealed record DocumentChecklistItemDto(
    int Id,
    string CheckName,
    bool IsPassed,
    string? Notes,
    int CheckedByUserId,
    string CheckedByName,
    DateTime CheckedAt);

public sealed record DocumentAccessHistoryDto(
    long Id,
    int AccessedByUserId,
    string AccessedByName,
    DocumentAccessType AccessType,
    string? IpAddress,
    DateTime AccessedAt);

public sealed record DocumentDetailDto(
    int Id,
    int? ClaimId,
    string? ClaimNumber,
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    DocumentCategory Category,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    string Sha256Checksum,
    DocumentStatus Status,
    int? AssignedVerifierUserId,
    string? AssignedVerifierName,
    int UploadedByUserId,
    string UploadedByName,
    string? ReviewerComments,
    string? RejectionReason,
    int Version,
    int? ReplacesDocumentId,
    string RowVersion,
    DateTime UploadedAt,
    DateTime? VerifiedAt,
    IReadOnlyList<DocumentChecklistItemDto> ChecklistItems,
    IReadOnlyList<DocumentAccessHistoryDto> AccessHistory);

public sealed record DocumentDownloadResult(
    Stream Content,
    string ContentType,
    string FileName);

public sealed record UploadDocumentCommand(
    int CustomerId,
    int? ClaimId,
    DocumentCategory Category,
    int? ReplacesDocumentId,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    Stream FileStream);

public sealed record AssignDocumentVerifierRequest(
    int? AssignedVerifierUserId,
    string RowVersion);

public sealed record UpsertChecklistItemRequest(
    string CheckName,
    bool IsPassed,
    string? Notes);

public sealed record VerifyDocumentRequest(
    DocumentStatus TargetStatus,
    string? ReviewerComments,
    string? RejectionReason,
    string RowVersion);

public interface IDocumentStorageService
{
    Task SaveAsync(string storageKey, Stream content, string contentType, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct = default);
    Task DeleteIfExistsAsync(string storageKey, CancellationToken ct = default);
}

public interface IDocumentService
{
    Task<PagedResult<DocumentListItemDto>> SearchAsync(
        string? search,
        DocumentCategory? category,
        DocumentStatus? status,
        int? claimId,
        int? customerId,
        int? assignedVerifierUserId,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<DocumentDetailDto> GetByIdAsync(int id, CancellationToken ct = default);

    Task<DocumentDetailDto> UploadAsync(
        UploadDocumentCommand command,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<DocumentDownloadResult> DownloadAsync(
        int id,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<DocumentDetailDto> AssignVerifierAsync(
        int id,
        AssignDocumentVerifierRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<DocumentDetailDto> AddChecklistItemAsync(
        int id,
        UpsertChecklistItemRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);

    Task<DocumentDetailDto> VerifyAsync(
        int id,
        VerifyDocumentRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default);
}

public sealed class AssignDocumentVerifierRequestValidator : AbstractValidator<AssignDocumentVerifierRequest>
{
    public AssignDocumentVerifierRequestValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class UpsertChecklistItemRequestValidator : AbstractValidator<UpsertChecklistItemRequest>
{
    public UpsertChecklistItemRequestValidator()
    {
        RuleFor(x => x.CheckName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public sealed class VerifyDocumentRequestValidator : AbstractValidator<VerifyDocumentRequest>
{
    public VerifyDocumentRequestValidator()
    {
        RuleFor(x => x.TargetStatus).IsInEnum();
        RuleFor(x => x.ReviewerComments).MaximumLength(1000);
        RuleFor(x => x.RejectionReason).MaximumLength(500);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}
