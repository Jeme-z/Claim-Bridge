using ClaimBridge.Api.Services;
using ClaimBridge.Application.Reporting;
using ClaimBridge.Domain.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;
    private readonly CurrentUserService _currentUser;

    public DashboardController(IDashboardService dashboardService, CurrentUserService currentUser)
    {
        _dashboardService = dashboardService;
        _currentUser = currentUser;
    }

    [HttpGet("management")]
    [Authorize(Policy = Permissions.ReportsRead)]
    [ProducesResponseType<ManagementDashboardDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ManagementDashboardDto>> GetManagement(CancellationToken ct)
    {
        return Ok(await _dashboardService.GetManagementDashboardAsync(ct));
    }

    [HttpGet("employee")]
    [ProducesResponseType<EmployeeDashboardDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<EmployeeDashboardDto>> GetEmployee(CancellationToken ct)
    {
        return Ok(await _dashboardService.GetEmployeeDashboardAsync(_currentUser.GetRequiredUserId(), ct));
    }
}
