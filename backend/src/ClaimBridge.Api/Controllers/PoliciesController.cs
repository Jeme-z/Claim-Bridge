using ClaimBridge.Api.Services;
using ClaimBridge.Api.Validation;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Application.Policies;
using ClaimBridge.Domain.Authorization;
using ClaimBridge.Domain.Enums;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class PoliciesController : ControllerBase
{
    private readonly IPolicyService _policyService;
    private readonly CurrentUserService _currentUser;

    public PoliciesController(IPolicyService policyService, CurrentUserService currentUser)
    {
        _policyService = policyService;
        _currentUser = currentUser;
    }

    [HttpGet]
    [Authorize(Policy = Permissions.PoliciesRead)]
    [ProducesResponseType<PagedResult<PolicyListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<PolicyListItemDto>>> Search(
        [FromQuery] string? search,
        [FromQuery] PolicyCategory? category,
        [FromQuery] PolicyStatus? status,
        [FromQuery] int? customerId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        return Ok(await _policyService.SearchAsync(search, category, status, customerId, page, pageSize, ct));
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = Permissions.PoliciesRead)]
    [ProducesResponseType<PolicyDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PolicyDetailDto>> GetById(int id, CancellationToken ct)
    {
        return Ok(await _policyService.GetByIdAsync(id, ct));
    }

    [HttpPost]
    [Authorize(Policy = Permissions.PoliciesWrite)]
    [ProducesResponseType<PolicyDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PolicyDetailDto>> Create(
        [FromBody] CreatePolicyRequest request,
        [FromServices] IValidator<CreatePolicyRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var created = await _policyService.CreateAsync(
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = Permissions.PoliciesWrite)]
    [ProducesResponseType<PolicyDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PolicyDetailDto>> Update(
        int id,
        [FromBody] UpdatePolicyRequest request,
        [FromServices] IValidator<UpdatePolicyRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var updated = await _policyService.UpdateAsync(
            id,
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return Ok(updated);
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Policy = Permissions.PoliciesWrite)]
    [ProducesResponseType<PolicyDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PolicyDetailDto>> UpdateStatus(
        int id,
        [FromBody] UpdatePolicyStatusRequest request,
        [FromServices] IValidator<UpdatePolicyStatusRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var updated = await _policyService.UpdateStatusAsync(
            id,
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return Ok(updated);
    }
}
