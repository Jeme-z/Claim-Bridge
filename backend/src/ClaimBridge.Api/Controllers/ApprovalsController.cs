using ClaimBridge.Api.Services;
using ClaimBridge.Api.Validation;
using ClaimBridge.Application.Approvals;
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
[Authorize(Policy = Permissions.ClaimsApprove)]
public sealed class ApprovalsController : ControllerBase
{
    private readonly IApprovalService _approvalService;
    private readonly CurrentUserService _currentUser;

    public ApprovalsController(IApprovalService approvalService, CurrentUserService currentUser)
    {
        _approvalService = approvalService;
        _currentUser = currentUser;
    }

    [HttpGet("pending")]
    [ProducesResponseType<PagedResult<PendingApprovalClaimDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<PendingApprovalClaimDto>>> GetPendingQueue(
        [FromQuery] string? search,
        [FromQuery] ClaimPriority? priority,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        return Ok(await _approvalService.GetPendingQueueAsync(search, priority, page, pageSize, ct));
    }

    [HttpGet("history")]
    [ProducesResponseType<PagedResult<ApprovalHistoryItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ApprovalHistoryItemDto>>> GetHistory(
        [FromQuery] string? search,
        [FromQuery] ApprovalDecision? decision,
        [FromQuery] int? claimId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        return Ok(await _approvalService.GetHistoryAsync(search, decision, claimId, page, pageSize, ct));
    }

    [HttpGet("reviewers")]
    [ProducesResponseType<IReadOnlyList<AssigneeOptionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssigneeOptionDto>>> GetEligibleReviewers(CancellationToken ct)
    {
        return Ok(await _approvalService.GetEligibleReviewersAsync(ct));
    }

    [HttpPatch("{claimId:int}/assign-reviewer")]
    [ProducesResponseType<PendingApprovalClaimDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PendingApprovalClaimDto>> AssignReviewer(
        int claimId,
        [FromBody] AssignApprovalReviewerRequest request,
        [FromServices] IValidator<AssignApprovalReviewerRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _approvalService.AssignReviewerAsync(
            claimId, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }

    [HttpPost("{claimId:int}/decide")]
    [ProducesResponseType<ApprovalHistoryItemDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ApprovalHistoryItemDto>> Decide(
        int claimId,
        [FromBody] SubmitApprovalDecisionRequest request,
        [FromServices] IValidator<SubmitApprovalDecisionRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _approvalService.DecideAsync(
            claimId, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }
}
