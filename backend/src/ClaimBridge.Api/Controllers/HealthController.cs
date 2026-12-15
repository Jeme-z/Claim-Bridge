using ClaimBridge.Application.Health;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class HealthController : ControllerBase
{
    private readonly IHealthStatusService _healthStatusService;

    public HealthController(IHealthStatusService healthStatusService)
    {
        _healthStatusService = healthStatusService;
    }

    [HttpGet]
    [ProducesResponseType<SystemHealthDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SystemHealthDto>> Get(CancellationToken cancellationToken)
    {
        var status = await _healthStatusService.GetHealthAsync(cancellationToken);
        return Ok(status);
    }
}
