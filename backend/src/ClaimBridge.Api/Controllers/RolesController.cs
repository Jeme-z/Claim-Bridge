using ClaimBridge.Api.Services;
using ClaimBridge.Application.Admin;
using ClaimBridge.Domain.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = Permissions.RolesManage)]
public sealed class RolesController : ControllerBase
{
    private readonly IRoleAdminService _roleAdminService;
    private readonly CurrentUserService _currentUser;

    public RolesController(IRoleAdminService roleAdminService, CurrentUserService currentUser)
    {
        _roleAdminService = roleAdminService;
        _currentUser = currentUser;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<RoleDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RoleDto>>> GetAll(CancellationToken ct)
    {
        return Ok(await _roleAdminService.GetAllAsync(ct));
    }

    [HttpGet("permissions")]
    [ProducesResponseType<IReadOnlyList<string>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<string>> GetAvailablePermissions()
    {
        return Ok(Permissions.All);
    }

    [HttpPut("{id:int}/permissions")]
    [ProducesResponseType<RoleDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RoleDto>> UpdatePermissions(
        int id,
        [FromBody] UpdateRolePermissionsRequest request,
        CancellationToken ct)
    {
        var updated = await _roleAdminService.UpdatePermissionsAsync(
            id,
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return Ok(updated);
    }
}
