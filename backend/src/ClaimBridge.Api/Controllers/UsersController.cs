using ClaimBridge.Api.Services;
using ClaimBridge.Api.Validation;
using ClaimBridge.Application.Admin;
using ClaimBridge.Domain.Authorization;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = Permissions.UsersManage)]
public sealed class UsersController : ControllerBase
{
    private readonly IUserAdminService _userAdminService;
    private readonly CurrentUserService _currentUser;

    public UsersController(IUserAdminService userAdminService, CurrentUserService currentUser)
    {
        _userAdminService = userAdminService;
        _currentUser = currentUser;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EmployeeListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EmployeeListItemDto>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] int? departmentId,
        [FromQuery] bool? isActive,
        CancellationToken ct)
    {
        return Ok(await _userAdminService.GetAllAsync(search, departmentId, isActive, ct));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<EmployeeListItemDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<EmployeeListItemDto>> GetById(int id, CancellationToken ct)
    {
        return Ok(await _userAdminService.GetByIdAsync(id, ct));
    }

    [HttpPost]
    [ProducesResponseType<EmployeeListItemDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<EmployeeListItemDto>> Create(
        [FromBody] CreateEmployeeRequest request,
        [FromServices] IValidator<CreateEmployeeRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var created = await _userAdminService.CreateAsync(
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<EmployeeListItemDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<EmployeeListItemDto>> Update(
        int id,
        [FromBody] UpdateEmployeeRequest request,
        [FromServices] IValidator<UpdateEmployeeRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var updated = await _userAdminService.UpdateAsync(
            id,
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return Ok(updated);
    }

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType<EmployeeListItemDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<EmployeeListItemDto>> UpdateStatus(
        int id,
        [FromBody] UpdateEmployeeStatusRequest request,
        CancellationToken ct)
    {
        var updated = await _userAdminService.SetActiveStatusAsync(
            id,
            request.IsActive,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return Ok(updated);
    }

    [HttpPost("{id:int}/revoke-sessions")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeSessions(int id, CancellationToken ct)
    {
        await _userAdminService.RevokeAllSessionsAsync(
            id,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return NoContent();
    }
}
