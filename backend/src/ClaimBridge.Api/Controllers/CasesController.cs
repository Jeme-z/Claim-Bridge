using ClaimBridge.Api.Services;
using ClaimBridge.Api.Validation;
using ClaimBridge.Application.Cases;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Authorization;
using ClaimBridge.Domain.Enums;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class CasesController : ControllerBase
{
    private readonly ICaseService _caseService;
    private readonly CurrentUserService _currentUser;

    public CasesController(ICaseService caseService, CurrentUserService currentUser)
    {
        _caseService = caseService;
        _currentUser = currentUser;
    }

    [HttpGet]
    [Authorize(Policy = Permissions.CasesRead)]
    [ProducesResponseType<PagedResult<CaseListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<CaseListItemDto>>> Search(
        [FromQuery] string? search,
        [FromQuery] CaseStatus? status,
        [FromQuery] CasePriority? priority,
        [FromQuery] int? assignedToUserId,
        [FromQuery] int? claimId,
        [FromQuery] bool overdueOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        return Ok(await _caseService.SearchAsync(
            search, status, priority, assignedToUserId, claimId, overdueOnly, page, pageSize, ct));
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = Permissions.CasesRead)]
    [ProducesResponseType<CaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CaseDetailDto>> GetById(int id, CancellationToken ct)
    {
        return Ok(await _caseService.GetByIdAsync(id, ct));
    }

    [HttpGet("workload")]
    [Authorize(Policy = Permissions.CasesRead)]
    [ProducesResponseType<IReadOnlyList<EmployeeWorkloadDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EmployeeWorkloadDto>>> GetWorkload(CancellationToken ct)
    {
        return Ok(await _caseService.GetWorkloadAsync(ct));
    }

    [HttpGet("assignees")]
    [Authorize(Policy = Permissions.CasesWrite)]
    [ProducesResponseType<IReadOnlyList<AssigneeOptionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssigneeOptionDto>>> GetAssignees(CancellationToken ct)
    {
        return Ok(await _caseService.GetAssigneesAsync(ct));
    }

    [HttpPost]
    [Authorize(Policy = Permissions.CasesWrite)]
    [ProducesResponseType<CaseDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CaseDetailDto>> Create(
        [FromBody] CreateCaseRequest request,
        [FromServices] IValidator<CreateCaseRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var created = await _caseService.CreateAsync(
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPatch("{id:int}/assign")]
    [Authorize(Policy = Permissions.CasesWrite)]
    [ProducesResponseType<CaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CaseDetailDto>> Assign(
        int id,
        [FromBody] AssignCaseRequest request,
        [FromServices] IValidator<AssignCaseRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _caseService.AssignAsync(
            id, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Policy = Permissions.CasesWrite)]
    [ProducesResponseType<CaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CaseDetailDto>> UpdateStatus(
        int id,
        [FromBody] UpdateCaseStatusRequest request,
        [FromServices] IValidator<UpdateCaseStatusRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _caseService.UpdateStatusAsync(
            id, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }

    [HttpPost("{id:int}/escalate")]
    [Authorize(Policy = Permissions.CasesEscalate)]
    [ProducesResponseType<CaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CaseDetailDto>> Escalate(
        int id,
        [FromBody] EscalateCaseRequest request,
        [FromServices] IValidator<EscalateCaseRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _caseService.EscalateAsync(
            id, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }

    [HttpPost("{id:int}/comments")]
    [Authorize(Policy = Permissions.CasesWrite)]
    [ProducesResponseType<CaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CaseDetailDto>> AddComment(
        int id,
        [FromBody] AddCaseCommentRequest request,
        [FromServices] IValidator<AddCaseCommentRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _caseService.AddCommentAsync(
            id, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }
}
