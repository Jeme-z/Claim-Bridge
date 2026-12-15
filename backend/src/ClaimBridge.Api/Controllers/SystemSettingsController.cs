using ClaimBridge.Api.Services;
using ClaimBridge.Api.Validation;
using ClaimBridge.Application.Admin;
using ClaimBridge.Domain.Authorization;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/admin/settings")]
[Authorize(Policy = Permissions.AdminSettings)]
public sealed class SystemSettingsController : ControllerBase
{
    private readonly ISystemSettingService _settingService;
    private readonly CurrentUserService _currentUser;

    public SystemSettingsController(ISystemSettingService settingService, CurrentUserService currentUser)
    {
        _settingService = settingService;
        _currentUser = currentUser;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SystemSettingDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SystemSettingDto>>> GetAll(CancellationToken ct)
    {
        return Ok(await _settingService.GetAllAsync(ct));
    }

    [HttpPut("{key}")]
    [ProducesResponseType<SystemSettingDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SystemSettingDto>> Update(
        string key,
        [FromBody] UpdateSystemSettingRequest request,
        [FromServices] IValidator<UpdateSystemSettingRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        return Ok(await _settingService.UpdateAsync(
            key, request, _currentUser.GetRequiredUserId(), _currentUser.IpAddress, ct));
    }
}
