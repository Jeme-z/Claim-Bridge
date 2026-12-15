using ClaimBridge.Application.Audit;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Domain.Authorization;
using ClaimBridge.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = Permissions.AuditRead)]
public sealed class AuditController : ControllerBase
{
    private readonly IAuditService _auditService;

    public AuditController(IAuditService auditService)
    {
        _auditService = auditService;
    }

    [HttpGet("logs")]
    [ProducesResponseType<PagedResult<AuditLogDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> SearchLogs(
        [FromQuery] string? search,
        [FromQuery] string? action,
        [FromQuery] string? entityType,
        [FromQuery] int? userId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        return Ok(await _auditService.SearchLogsAsync(
            search, action, entityType, userId, fromUtc, toUtc, page, pageSize, ct));
    }

    [HttpGet("document-access")]
    [ProducesResponseType<PagedResult<DocumentAccessAuditDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<DocumentAccessAuditDto>>> SearchDocumentAccess(
        [FromQuery] string? search,
        [FromQuery] DocumentAccessType? accessType,
        [FromQuery] int? documentId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        return Ok(await _auditService.SearchDocumentAccessAsync(
            search, accessType, documentId, page, pageSize, ct));
    }

    [HttpGet("claim-history")]
    [ProducesResponseType<PagedResult<ClaimStatusAuditDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ClaimStatusAuditDto>>> SearchClaimHistory(
        [FromQuery] string? search,
        [FromQuery] int? claimId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        return Ok(await _auditService.SearchClaimHistoryAsync(search, claimId, page, pageSize, ct));
    }
}
