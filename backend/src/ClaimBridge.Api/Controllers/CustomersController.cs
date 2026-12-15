using ClaimBridge.Api.Services;
using ClaimBridge.Api.Validation;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Application.Customers;
using ClaimBridge.Domain.Authorization;
using ClaimBridge.Domain.Enums;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimBridge.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class CustomersController : ControllerBase
{
    private readonly ICustomerService _customerService;
    private readonly CurrentUserService _currentUser;

    public CustomersController(ICustomerService customerService, CurrentUserService currentUser)
    {
        _customerService = customerService;
        _currentUser = currentUser;
    }

    [HttpGet]
    [Authorize(Policy = Permissions.CustomersRead)]
    [ProducesResponseType<PagedResult<CustomerListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<CustomerListItemDto>>> Search(
        [FromQuery] string? search,
        [FromQuery] CustomerStatus? status,
        [FromQuery] KycStatus? kycStatus,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        return Ok(await _customerService.SearchAsync(search, status, kycStatus, page, pageSize, ct));
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = Permissions.CustomersRead)]
    [ProducesResponseType<CustomerDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CustomerDetailDto>> GetById(int id, CancellationToken ct)
    {
        return Ok(await _customerService.GetByIdAsync(id, ct));
    }

    [HttpPost]
    [Authorize(Policy = Permissions.CustomersWrite)]
    [ProducesResponseType<CustomerDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CustomerDetailDto>> Create(
        [FromBody] CreateCustomerRequest request,
        [FromServices] IValidator<CreateCustomerRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var created = await _customerService.CreateAsync(
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = Permissions.CustomersWrite)]
    [ProducesResponseType<CustomerDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CustomerDetailDto>> Update(
        int id,
        [FromBody] UpdateCustomerRequest request,
        [FromServices] IValidator<UpdateCustomerRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var updated = await _customerService.UpdateAsync(
            id,
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return Ok(updated);
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Policy = Permissions.CustomersWrite)]
    [ProducesResponseType<CustomerDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CustomerDetailDto>> UpdateStatus(
        int id,
        [FromBody] UpdateCustomerStatusRequest request,
        [FromServices] IValidator<UpdateCustomerStatusRequest> validator,
        CancellationToken ct)
    {
        var validationError = await this.ValidateRequestAsync(validator, request, ct);
        if (validationError is not null) return validationError;

        var updated = await _customerService.UpdateStatusAsync(
            id,
            request,
            _currentUser.GetRequiredUserId(),
            _currentUser.IpAddress,
            ct);

        return Ok(updated);
    }
}
