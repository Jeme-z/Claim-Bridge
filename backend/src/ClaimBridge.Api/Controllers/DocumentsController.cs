using ClaimBridge.Api.Services;
using ClaimBridge.Api.Validation;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Application.Documents;
using ClaimBridge.Domain.Authorization;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Enums;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class DocumentsController : ControllerBase
{
    private readonly IDocumentService _documentService;
    private readonly IClaimService _claimService;
    private readonly CurrentUserService _currentUser;

    public DocumentsController(
        IDocumentService documentService,
        IClaimService claimService,
        CurrentUserService currentUser)
    {
        _documentService = documentService;
        _claimService = claimService;
        _currentUser = currentUser;
    }

    [HttpGet]
    [Authorize(Policy = Permissions.DocumentsRead)]
    [ProducesResponseType<PagedResult<DocumentListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<DocumentListItemDto>>> Search(
        [FromQuery] string? search,
        [FromQuery] DocumentCategory? category,
        [FromQuery] DocumentStatus? status,
        [FromQuery] int? claimId,
        [FromQuery] int? customerId,
        [FromQuery] int? assignedVerifierUserId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        return Ok(await _documentService.SearchAsync(
            search, category, status, claimId, customerId, assignedVerifierUserId, page, pageSize, ct));
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = Permissions.DocumentsRead)]
    [ProducesResponseType<DocumentDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentDetailDto>> GetById(int id, CancellationToken ct)
    {
        return Ok(await _documentService.GetByIdAsync(id, ct));
    }

    [HttpGet("verifiers")]
    [Authorize(Policy = Permissions.DocumentsVerify)]
    [ProducesResponseType<IReadOnlyList<AssigneeOptionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssigneeOptionDto>>> GetVerifiers(CancellationToken ct)
    {
        return Ok(await _claimService.GetAssigneesAsync(ct));
    }

    [HttpPost("upload")]
    [Authorize(Policy = Permissions.DocumentsUpload)]
    [RequestSizeLimit(12 * 1024 * 1024)]
    [ProducesResponseType<DocumentDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DocumentDetailDto>> Upload(
        [FromForm] int customerId,
        [FromForm] int? claimId,
        [FromForm] DocumentCategory category,
        [FromForm] int? replacesDocumentId,
        [FromForm] IFormFile? file,
        CancellationToken ct)
    {
        if (file is null)
        {
            throw new BusinessRuleException("A file must be attached to upload.", "file_required");
        }

        await using var stream = file.OpenReadStream();
        var command = new UploadDocumentCommand(
            customerId,
            claimId,
            category,
            replacesDocumentId,
            file.FileName,
            file.ContentType,
            file.Length,
            stream);

        var created = await _documentService.UploadAsync(
            command,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpGet("{id:int}/download")]
    [Authorize(Policy = Permissions.DocumentsRead)]
    public async Task<IActionResult> Download(int id, CancellationToken ct)
    {
        var result = await _documentService.DownloadAsync(
            id,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return File(result.Content, result.ContentType, result.FileName);
    }

    [HttpPatch("{id:int}/assign")]
    [Authorize(Policy = Permissions.DocumentsVerify)]
    [ProducesResponseType<DocumentDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentDetailDto>> AssignVerifier(
        int id,
        [FromBody] AssignDocumentVerifierRequest request,
        [FromServices] IValidator<AssignDocumentVerifierRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _documentService.AssignVerifierAsync(
            id, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }

    [HttpPost("{id:int}/checklist")]
    [Authorize(Policy = Permissions.DocumentsVerify)]
    [ProducesResponseType<DocumentDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentDetailDto>> AddChecklistItem(
        int id,
        [FromBody] UpsertChecklistItemRequest request,
        [FromServices] IValidator<UpsertChecklistItemRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _documentService.AddChecklistItemAsync(
            id, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }

    [HttpPatch("{id:int}/verify")]
    [Authorize(Policy = Permissions.DocumentsVerify)]
    [ProducesResponseType<DocumentDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentDetailDto>> Verify(
        int id,
        [FromBody] VerifyDocumentRequest request,
        [FromServices] IValidator<VerifyDocumentRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _documentService.VerifyAsync(
            id, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }
}
