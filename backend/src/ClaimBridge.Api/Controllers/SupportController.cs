using ClaimBridge.Api.Services;
using ClaimBridge.Api.Validation;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Application.Support;
using ClaimBridge.Domain.Authorization;
using ClaimBridge.Domain.Enums;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/support")]
[Authorize]
public sealed class SupportController : ControllerBase
{
    private readonly ISupportService _supportService;
    private readonly CurrentUserService _currentUser;

    public SupportController(ISupportService supportService, CurrentUserService currentUser)
    {
        _supportService = supportService;
        _currentUser = currentUser;
    }

    [HttpGet("tickets")]
    [Authorize(Policy = Permissions.SupportRead)]
    [ProducesResponseType<PagedResult<SupportTicketListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<SupportTicketListItemDto>>> Search(
        [FromQuery] string? search,
        [FromQuery] TicketCategory? category,
        [FromQuery] TicketPriority? priority,
        [FromQuery] TicketStatus? status,
        [FromQuery] int? assignedToUserId,
        [FromQuery] int? customerId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        return Ok(await _supportService.SearchAsync(
            search, category, priority, status, assignedToUserId, customerId, page, pageSize, ct));
    }

    [HttpGet("tickets/{id:int}")]
    [Authorize(Policy = Permissions.SupportRead)]
    [ProducesResponseType<SupportTicketDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SupportTicketDetailDto>> GetById(int id, CancellationToken ct)
    {
        return Ok(await _supportService.GetByIdAsync(id, ct));
    }

    [HttpGet("assignees")]
    [Authorize(Policy = Permissions.SupportWrite)]
    [ProducesResponseType<IReadOnlyList<AssigneeOptionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssigneeOptionDto>>> GetAssignees(CancellationToken ct)
    {
        return Ok(await _supportService.GetAssigneesAsync(ct));
    }

    [HttpPost("tickets")]
    [Authorize(Policy = Permissions.SupportWrite)]
    [ProducesResponseType<SupportTicketDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<SupportTicketDetailDto>> Create(
        [FromBody] CreateSupportTicketRequest request,
        [FromServices] IValidator<CreateSupportTicketRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var created = await _supportService.CreateAsync(
            request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPatch("tickets/{id:int}/assign")]
    [Authorize(Policy = Permissions.SupportWrite)]
    [ProducesResponseType<SupportTicketDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SupportTicketDetailDto>> Assign(
        int id,
        [FromBody] AssignSupportTicketRequest request,
        [FromServices] IValidator<AssignSupportTicketRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _supportService.AssignAsync(
            id, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }

    [HttpPatch("tickets/{id:int}/status")]
    [Authorize(Policy = Permissions.SupportWrite)]
    [ProducesResponseType<SupportTicketDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SupportTicketDetailDto>> UpdateStatus(
        int id,
        [FromBody] UpdateSupportTicketStatusRequest request,
        [FromServices] IValidator<UpdateSupportTicketStatusRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _supportService.UpdateStatusAsync(
            id, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }

    [HttpPost("tickets/{id:int}/messages")]
    [Authorize(Policy = Permissions.SupportWrite)]
    [ProducesResponseType<SupportTicketDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SupportTicketDetailDto>> AddMessage(
        int id,
        [FromBody] AddTicketMessageRequest request,
        [FromServices] IValidator<AddTicketMessageRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _supportService.AddMessageAsync(
            id, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }
}
