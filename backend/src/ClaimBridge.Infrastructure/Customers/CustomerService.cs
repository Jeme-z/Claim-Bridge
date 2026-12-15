using System.Text.Json;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Application.Customers;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Customers;

public sealed class CustomerService : ICustomerService
{
    private readonly ClaimBridgeDbContext _dbContext;

    public CustomerService(ClaimBridgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<CustomerListItemDto>> SearchAsync(
        string? search,
        CustomerStatus? status,
        KycStatus? kycStatus,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Customers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c =>
                c.CustomerCode.Contains(term) ||
                c.FullName.Contains(term) ||
                c.Email.Contains(term) ||
                c.Phone.Contains(term));
        }

        if (status.HasValue)
        {
            query = query.Where(c => c.Status == status.Value);
        }

        if (kycStatus.HasValue)
        {
            query = query.Where(c => c.KycStatus == kycStatus.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(c => new CustomerListItemDto(
                c.Id,
                c.CustomerCode,
                c.FullName,
                c.Email,
                c.Phone,
                c.City,
                c.State,
                c.Status,
                c.KycStatus,
                c.Policies.Count,
                c.Claims.Count,
                c.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<CustomerListItemDto>(items, totalCount, safePage, safePageSize);
    }

    public async Task<CustomerDetailDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var customer = await _dbContext.Customers
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CustomerDetailDto(
                c.Id,
                c.CustomerCode,
                c.FullName,
                c.Email,
                c.Phone,
                c.AddressLine,
                c.City,
                c.State,
                c.PostalCode,
                c.Status,
                c.KycStatus,
                c.CreatedAt,
                c.UpdatedAt,
                c.Policies
                    .OrderByDescending(p => p.CreatedAt)
                    .Select(p => new CustomerPolicySummaryDto(
                        p.Id,
                        p.PolicyNumber,
                        p.Category,
                        p.PlanName,
                        p.CoverageAmount,
                        p.PremiumAmount,
                        p.StartDate,
                        p.ExpiryDate,
                        p.Status))
                    .ToList(),
                c.Claims
                    .OrderByDescending(cl => cl.CreatedAt)
                    .Select(cl => new CustomerClaimSummaryDto(
                        cl.Id,
                        cl.ClaimNumber,
                        cl.Policy.PolicyNumber,
                        cl.Title,
                        cl.ClaimedAmount,
                        cl.ApprovedAmount,
                        cl.Priority,
                        cl.Status,
                        cl.CreatedAt))
                    .ToList()))
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException($"Customer #{id} was not found.", "customer_not_found");

        return customer;
    }

    public async Task<CustomerDetailDto> CreateAsync(
        CreateCustomerRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await _dbContext.Customers.AnyAsync(c => c.Email == normalizedEmail, ct))
        {
            throw new ConflictException("A customer with this email address already exists.", "duplicate_customer_email");
        }

        var nextSeq = (await _dbContext.Customers.MaxAsync(c => (int?)c.Id, ct) ?? 0) + 1;
        var now = DateTime.UtcNow;
        var customerCode = $"CUST-{now.Year}-{nextSeq:D5}";

        var customer = new Customer
        {
            CustomerCode = customerCode,
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            Phone = request.Phone.Trim(),
            AddressLine = request.AddressLine?.Trim(),
            City = request.City?.Trim(),
            State = request.State?.Trim(),
            PostalCode = request.PostalCode?.Trim(),
            Status = CustomerStatus.Active,
            KycStatus = KycStatus.Pending,
            CreatedByUserId = actorUserId,
            CreatedAt = now,
            UpdatedAt = now
        };

        _dbContext.Customers.Add(customer);
        await _dbContext.SaveChangesAsync(ct);

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "CustomerCreated",
            EntityType = "Customer",
            EntityId = customer.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { customer.CustomerCode, customer.FullName, customer.Email }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync(ct);

        return await GetByIdAsync(customer.Id, ct);
    }

    public async Task<CustomerDetailDto> UpdateAsync(
        int id,
        UpdateCustomerRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var customer = await _dbContext.Customers.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Customer #{id} was not found.", "customer_not_found");

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var duplicateEmail = await _dbContext.Customers
            .AnyAsync(c => c.Id != id && c.Email == normalizedEmail, ct);
        if (duplicateEmail)
        {
            throw new ConflictException("Another customer already uses this email address.", "duplicate_customer_email");
        }

        customer.FullName = request.FullName.Trim();
        customer.Email = normalizedEmail;
        customer.Phone = request.Phone.Trim();
        customer.AddressLine = request.AddressLine?.Trim();
        customer.City = request.City?.Trim();
        customer.State = request.State?.Trim();
        customer.PostalCode = request.PostalCode?.Trim();
        customer.UpdatedAt = DateTime.UtcNow;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "CustomerUpdated",
            EntityType = "Customer",
            EntityId = customer.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { customer.FullName, customer.Email, customer.Phone }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(ct);
        return await GetByIdAsync(customer.Id, ct);
    }

    public async Task<CustomerDetailDto> UpdateStatusAsync(
        int id,
        UpdateCustomerStatusRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var customer = await _dbContext.Customers.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Customer #{id} was not found.", "customer_not_found");

        var oldValues = new { customer.Status, customer.KycStatus };
        customer.Status = request.Status;
        customer.KycStatus = request.KycStatus;
        customer.UpdatedAt = DateTime.UtcNow;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "CustomerStatusUpdated",
            EntityType = "Customer",
            EntityId = customer.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(oldValues),
            NewValuesJson = JsonSerializer.Serialize(new { customer.Status, customer.KycStatus }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(ct);
        return await GetByIdAsync(customer.Id, ct);
    }
}
