using ClaimBridge.Api.Services;
using ClaimBridge.Api.Validation;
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
public sealed class ClaimsController : ControllerBase
{
    private readonly IClaimService _claimService;
    private readonly CurrentUserService _currentUser;

    public ClaimsController(IClaimService claimService, CurrentUserService currentUser)
    {
        _claimService = claimService;
        _currentUser = currentUser;
    }

    [HttpGet]
    [Authorize(Policy = Permissions.ClaimsRead)]
    [ProducesResponseType<PagedResult<ClaimListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ClaimListItemDto>>> Search(
        [FromQuery] string? search,
        [FromQuery] ClaimStatus? status,
        [FromQuery] ClaimPriority? priority,
        [FromQuery] int? assignedToUserId,
        [FromQuery] int? customerId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        return Ok(await _claimService.SearchAsync(
            search, status, priority, assignedToUserId, customerId, page, pageSize, ct));
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = Permissions.ClaimsRead)]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClaimDetailDto>> GetById(int id, CancellationToken ct)
    {
        return Ok(await _claimService.GetByIdAsync(id, ct));
    }

    [HttpGet("assignees")]
    [Authorize(Policy = Permissions.ClaimsTransition)]
    [ProducesResponseType<IReadOnlyList<AssigneeOptionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssigneeOptionDto>>> GetAssignees(CancellationToken ct)
    {
        return Ok(await _claimService.GetAssigneesAsync(ct));
    }

    [HttpPost]
    [Authorize(Policy = Permissions.ClaimsWrite)]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ClaimDetailDto>> Create(
        [FromBody] CreateClaimRequest request,
        [FromServices] IValidator<CreateClaimRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var created = await _claimService.CreateAsync(
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = Permissions.ClaimsWrite)]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClaimDetailDto>> Update(
        int id,
        [FromBody] UpdateClaimRequest request,
        [FromServices] IValidator<UpdateClaimRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var updated = await _claimService.UpdateAsync(
            id,
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return Ok(updated);
    }

    [HttpPost("{id:int}/transition")]
    [Authorize(Policy = Permissions.ClaimsTransition)]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClaimDetailDto>> TransitionStatus(
        int id,
        [FromBody] TransitionClaimStatusRequest request,
        [FromServices] IValidator<TransitionClaimStatusRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var canApprove = _currentUser.IsInRole(RoleNames.SystemAdmin) ||
                         _currentUser.HasPermission(Permissions.ClaimsApprove);

        var updated = await _claimService.TransitionStatusAsync(
            id,
            request,
            _currentUser.GetRequiredUserId(),
            canApprove,
            _currentUser.IpAddress,
            ct);

        return Ok(updated);
    }

    [HttpPatch("{id:int}/assign")]
    [Authorize(Policy = Permissions.ClaimsTransition)]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClaimDetailDto>> Assign(
        int id,
        [FromBody] AssignClaimRequest request,
        [FromServices] IValidator<AssignClaimRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var updated = await _claimService.AssignAsync(
            id,
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return Ok(updated);
    }
}
