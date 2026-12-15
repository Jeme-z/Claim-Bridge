using System.Text.Json;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Application.Support;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Support;

public sealed class SupportService : ISupportService
{
    private readonly ClaimBridgeDbContext _dbContext;

    public SupportService(ClaimBridgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<SupportTicketListItemDto>> SearchAsync(
        string? search,
        TicketCategory? category,
        TicketPriority? priority,
        TicketStatus? status,
        int? assignedToUserId,
        int? customerId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.SupportTickets
            .AsNoTracking()
            .Include(t => t.Customer)
            .Include(t => t.Claim)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t =>
                t.TicketNumber.Contains(term) ||
                t.Subject.Contains(term) ||
                t.Customer.FullName.Contains(term) ||
                t.Customer.CustomerCode.Contains(term) ||
                (t.Claim != null && t.Claim.ClaimNumber.Contains(term)));
        }

        if (category.HasValue)
        {
            query = query.Where(t => t.Category == category.Value);
        }

        if (priority.HasValue)
        {
            query = query.Where(t => t.Priority == priority.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(t => t.Status == status.Value);
        }

        if (assignedToUserId.HasValue)
        {
            query = query.Where(t => t.AssignedToUserId == assignedToUserId.Value);
        }

        if (customerId.HasValue)
        {
            query = query.Where(t => t.CustomerId == customerId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var rawItems = await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(t => new
            {
                t.Id,
                t.TicketNumber,
                t.CustomerId,
                CustomerCode = t.Customer.CustomerCode,
                CustomerName = t.Customer.FullName,
                t.ClaimId,
                ClaimNumber = t.Claim != null ? t.Claim.ClaimNumber : null,
                t.Category,
                t.Priority,
                t.Status,
                t.Subject,
                t.AssignedToUserId,
                t.CreatedAt,
                t.ResolvedAt
            })
            .ToListAsync(ct);

        var assigneeIds = rawItems
            .Where(x => x.AssignedToUserId.HasValue)
            .Select(x => x.AssignedToUserId!.Value)
            .Distinct()
            .ToList();

        var assigneeNames = assigneeIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => assigneeIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var items = rawItems.Select(x => new SupportTicketListItemDto(
            x.Id,
            x.TicketNumber,
            x.CustomerId,
            x.CustomerCode,
            x.CustomerName,
            x.ClaimId,
            x.ClaimNumber,
            x.Category,
            x.Priority,
            x.Status,
            x.Subject,
            x.AssignedToUserId,
            x.AssignedToUserId.HasValue ? assigneeNames.GetValueOrDefault(x.AssignedToUserId.Value) : null,
            x.CreatedAt,
            x.ResolvedAt)).ToList();

        return new PagedResult<SupportTicketListItemDto>(items, totalCount, safePage, safePageSize);
    }

    public async Task<SupportTicketDetailDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var ticket = await _dbContext.SupportTickets
            .AsNoTracking()
            .Include(t => t.Customer)
            .Include(t => t.Claim)
            .Include(t => t.Messages)
            .FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException($"Support ticket #{id} was not found.", "ticket_not_found");

        var userIds = ticket.Messages
            .Where(m => m.AuthorUserId.HasValue)
            .Select(m => m.AuthorUserId!.Value)
            .ToHashSet();
        if (ticket.AssignedToUserId.HasValue)
        {
            userIds.Add(ticket.AssignedToUserId.Value);
        }

        var userNames = userIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var messageDtos = ticket.Messages
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.Id)
            .Select(m => new TicketMessageDto(
                m.Id,
                m.AuthorUserId,
                m.SenderType == TicketSenderType.CustomerSimulated
                    ? $"{ticket.Customer.FullName} (Customer)"
                    : m.AuthorUserId.HasValue
                        ? userNames.GetValueOrDefault(m.AuthorUserId.Value, $"Employee #{m.AuthorUserId.Value}")
                        : "Employee",
                m.SenderType,
                m.IsInternal,
                m.MessageBody,
                m.CreatedAt))
            .ToList();

        return new SupportTicketDetailDto(
            ticket.Id,
            ticket.TicketNumber,
            ticket.CustomerId,
            ticket.Customer.CustomerCode,
            ticket.Customer.FullName,
            ticket.Customer.Email,
            ticket.ClaimId,
            ticket.Claim?.ClaimNumber,
            ticket.Category,
            ticket.Priority,
            ticket.Status,
            ticket.AssignedToUserId,
            ticket.AssignedToUserId.HasValue ? userNames.GetValueOrDefault(ticket.AssignedToUserId.Value) : null,
            ticket.Subject,
            ticket.Description,
            ticket.ResolutionNotes,
            Convert.ToBase64String(ticket.RowVersion),
            ticket.CreatedAt,
            ticket.UpdatedAt,
            ticket.ResolvedAt,
            messageDtos);
    }

    public async Task<IReadOnlyList<AssigneeOptionDto>> GetAssigneesAsync(CancellationToken ct = default)
    {
        return await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new AssigneeOptionDto(u.Id, u.EmployeeCode, u.FullName, u.JobTitle))
            .ToListAsync(ct);
    }

    public async Task<SupportTicketDetailDto> CreateAsync(
        CreateSupportTicketRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var customerExists = await _dbContext.Customers.AnyAsync(c => c.Id == request.CustomerId, ct);
        if (!customerExists)
        {
            throw new NotFoundException($"Customer #{request.CustomerId} was not found.", "customer_not_found");
        }

        if (request.ClaimId.HasValue)
        {
            var claim = await _dbContext.Claims
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.ClaimId.Value, ct)
                ?? throw new NotFoundException($"Claim #{request.ClaimId.Value} was not found.", "claim_not_found");

            if (claim.CustomerId != request.CustomerId)
            {
                throw new BusinessRuleException(
                    "Linked claim does not belong to the selected customer.",
                    "claim_customer_mismatch");
            }
        }

        if (request.AssignedToUserId.HasValue)
        {
            await EnsureActiveEmployeeAsync(request.AssignedToUserId.Value, ct);
        }

        var now = DateTime.UtcNow;
        var nextSeq = (await _dbContext.SupportTickets.MaxAsync(t => (int?)t.Id, ct) ?? 0) + 1;
        var ticketNumber = $"TKT-{now.Year}-{nextSeq:D5}";

        var ticket = new SupportTicket
        {
            TicketNumber = ticketNumber,
            CustomerId = request.CustomerId,
            ClaimId = request.ClaimId,
            Category = request.Category,
            Priority = request.Priority,
            Status = request.AssignedToUserId.HasValue ? TicketStatus.Assigned : TicketStatus.New,
            AssignedToUserId = request.AssignedToUserId,
            CreatedByUserId = actorUserId,
            Subject = request.Subject.Trim(),
            Description = request.Description.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        _dbContext.SupportTickets.Add(ticket);
        await _dbContext.SaveChangesAsync(ct);

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "SupportTicketCreated",
            EntityType = "SupportTicket",
            EntityId = ticket.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new
            {
                ticket.TicketNumber,
                ticket.CustomerId,
                ticket.Category,
                ticket.Priority
            }),
            IpAddress = ipAddress,
            OccurredAt = now
        });
        await _dbContext.SaveChangesAsync(ct);

        return await GetByIdAsync(ticket.Id, ct);
    }

    public async Task<SupportTicketDetailDto> AssignAsync(
        int id,
        AssignSupportTicketRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var ticket = await _dbContext.SupportTickets.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException($"Support ticket #{id} was not found.", "ticket_not_found");

        if (request.AssignedToUserId.HasValue)
        {
            await EnsureActiveEmployeeAsync(request.AssignedToUserId.Value, ct);
        }

        ApplyRowVersion(ticket, request.RowVersion);

        var oldAssignee = ticket.AssignedToUserId;
        ticket.AssignedToUserId = request.AssignedToUserId;
        if (ticket.Status == TicketStatus.New && request.AssignedToUserId.HasValue)
        {
            ticket.Status = TicketStatus.Assigned;
        }
        ticket.UpdatedAt = DateTime.UtcNow;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "SupportTicketAssigned",
            EntityType = "SupportTicket",
            EntityId = ticket.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(new { AssignedToUserId = oldAssignee }),
            NewValuesJson = JsonSerializer.Serialize(new { ticket.AssignedToUserId, ticket.Status }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(ticket.Id, ct);
    }

    public async Task<SupportTicketDetailDto> UpdateStatusAsync(
        int id,
        UpdateSupportTicketStatusRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var ticket = await _dbContext.SupportTickets.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException($"Support ticket #{id} was not found.", "ticket_not_found");

        var combinedResolution = !string.IsNullOrWhiteSpace(request.ResolutionNotes)
            ? request.ResolutionNotes.Trim()
            : ticket.ResolutionNotes;

        if (request.Status is TicketStatus.Resolved or TicketStatus.Closed
            && string.IsNullOrWhiteSpace(combinedResolution))
        {
            throw new BusinessRuleException(
                "Resolution notes are required when resolving or closing a support ticket.",
                "resolution_notes_required");
        }

        ApplyRowVersion(ticket, request.RowVersion);

        var now = DateTime.UtcNow;
        var oldStatus = ticket.Status;
        ticket.Status = request.Status;
        ticket.ResolutionNotes = combinedResolution;
        ticket.UpdatedAt = now;

        if (request.Status is TicketStatus.Resolved or TicketStatus.Closed)
        {
            ticket.ResolvedAt ??= now;
        }
        else
        {
            ticket.ResolvedAt = null;
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "SupportTicketStatusUpdated",
            EntityType = "SupportTicket",
            EntityId = ticket.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(new { Status = oldStatus }),
            NewValuesJson = JsonSerializer.Serialize(new { ticket.Status, ticket.ResolutionNotes }),
            IpAddress = ipAddress,
            OccurredAt = now
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(ticket.Id, ct);
    }

    public async Task<SupportTicketDetailDto> AddMessageAsync(
        int id,
        AddTicketMessageRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var ticket = await _dbContext.SupportTickets.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException($"Support ticket #{id} was not found.", "ticket_not_found");

        if (request.SenderType == TicketSenderType.CustomerSimulated && request.IsInternal)
        {
            throw new BusinessRuleException(
                "Simulated customer replies cannot be internal notes.",
                "invalid_internal_customer_message");
        }

        var now = DateTime.UtcNow;
        _dbContext.TicketMessages.Add(new TicketMessage
        {
            TicketId = ticket.Id,
            AuthorUserId = request.SenderType == TicketSenderType.Employee ? actorUserId : null,
            SenderType = request.SenderType,
            IsInternal = request.IsInternal,
            MessageBody = request.MessageBody.Trim(),
            CreatedAt = now
        });

        if (request.SenderType == TicketSenderType.CustomerSimulated &&
            ticket.Status == TicketStatus.WaitingOnCustomer)
        {
            ticket.Status = TicketStatus.InProgress;
        }

        ticket.UpdatedAt = now;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "SupportTicketMessageAdded",
            EntityType = "SupportTicket",
            EntityId = ticket.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { request.SenderType, request.IsInternal }),
            IpAddress = ipAddress,
            OccurredAt = now
        });

        await _dbContext.SaveChangesAsync(ct);
        return await GetByIdAsync(ticket.Id, ct);
    }

    private async Task EnsureActiveEmployeeAsync(int userId, CancellationToken ct)
    {
        var exists = await _dbContext.Users.AnyAsync(u => u.Id == userId && u.IsActive, ct);
        if (!exists)
        {
            throw new BusinessRuleException("Selected employee does not exist or is inactive.", "invalid_assignee");
        }
    }

    private void ApplyRowVersion(SupportTicket ticket, string rowVersionBase64)
    {
        try
        {
            var bytes = Convert.FromBase64String(rowVersionBase64);
            _dbContext.Entry(ticket).Property(t => t.RowVersion).OriginalValue = bytes;
        }
        catch (FormatException)
        {
            throw new BusinessRuleException("Invalid concurrency token format.", "invalid_row_version");
        }
    }

    private async Task SaveWithConcurrencyCheckAsync(CancellationToken ct)
    {
        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException(
                "This support ticket was modified by another employee. Reload and try again.",
                "concurrency_conflict");
        }
    }
}
