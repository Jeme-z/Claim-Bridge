using ClaimBridge.Api.Services;
using ClaimBridge.Application.Reporting;
using ClaimBridge.Domain.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = Permissions.ReportsRead)]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportingService _reportingService;
    private readonly CurrentUserService _currentUser;

    public ReportsController(IReportingService reportingService, CurrentUserService currentUser)
    {
        _reportingService = reportingService;
        _currentUser = currentUser;
    }

    [HttpGet("catalog")]
    public ActionResult<IReadOnlyList<object>> GetCatalog()
    {
        return Ok(ReportTypes.Catalog.Select(r => new { r.Key, r.Title, r.Description }).ToList());
    }

    [HttpGet("{reportKey}")]
    [ProducesResponseType<ReportPageDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ReportPageDto>> Generate(
        string reportKey,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        var filter = new ReportQueryFilter(fromUtc, toUtc, status, search, page, pageSize);
        return Ok(await _reportingService.GenerateReportAsync(reportKey, filter, ct));
    }

    [HttpGet("{reportKey}/export")]
    public async Task<IActionResult> Export(
        string reportKey,
        [FromQuery] string format = "csv",
        [FromQuery] DateTime? fromUtc = null,
        [FromQuery] DateTime? toUtc = null,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        var filter = new ReportQueryFilter(fromUtc, toUtc, status, search, 1, int.MaxValue);
        var result = await _reportingService.ExportReportAsync(
            reportKey,
            filter,
            format,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return File(result.Content, result.ContentType, result.FileName);
    }
}
