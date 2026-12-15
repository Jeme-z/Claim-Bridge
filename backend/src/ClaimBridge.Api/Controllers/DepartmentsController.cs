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
[Authorize]
public sealed class DepartmentsController : ControllerBase
{
    private readonly IDepartmentService _departmentService;
    private readonly CurrentUserService _currentUser;

    public DepartmentsController(IDepartmentService departmentService, CurrentUserService currentUser)
    {
        _departmentService = departmentService;
        _currentUser = currentUser;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DepartmentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DepartmentDto>>> GetAll(CancellationToken ct)
    {
        return Ok(await _departmentService.GetAllAsync(ct));
    }

    [HttpPost]
    [Authorize(Policy = Permissions.DepartmentsManage)]
    [ProducesResponseType<DepartmentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DepartmentDto>> Create(
        [FromBody] CreateDepartmentRequest request,
        [FromServices] IValidator<CreateDepartmentRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var created = await _departmentService.CreateAsync(
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = Permissions.DepartmentsManage)]
    [ProducesResponseType<DepartmentDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DepartmentDto>> Update(
        int id,
        [FromBody] UpdateDepartmentRequest request,
        [FromServices] IValidator<UpdateDepartmentRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var updated = await _departmentService.UpdateAsync(
            id,
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return Ok(updated);
    }
}
