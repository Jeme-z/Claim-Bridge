using System.Security.Cryptography;
using System.Text.Json;
using ClaimBridge.Application.Common.Pagination;
using ClaimBridge.Application.Documents;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Documents;

public sealed class DocumentService : IDocumentService
{
    private readonly ClaimBridgeDbContext _dbContext;
    private readonly IDocumentStorageService _storageService;

    public DocumentService(
        ClaimBridgeDbContext dbContext,
        IDocumentStorageService storageService)
    {
        _dbContext = dbContext;
        _storageService = storageService;
    }

    public async Task<PagedResult<DocumentListItemDto>> SearchAsync(
        string? search,
        DocumentCategory? category,
        DocumentStatus? status,
        int? claimId,
        int? customerId,
        int? assignedVerifierUserId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.ClaimDocuments
            .AsNoTracking()
            .Include(d => d.Customer)
            .Include(d => d.Claim)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(d =>
                d.OriginalFileName.Contains(term) ||
                d.Customer.FullName.Contains(term) ||
                d.Customer.CustomerCode.Contains(term) ||
                (d.Claim != null && d.Claim.ClaimNumber.Contains(term)));
        }

        if (category.HasValue)
        {
            query = query.Where(d => d.Category == category.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(d => d.Status == status.Value);
        }

        if (claimId.HasValue)
        {
            query = query.Where(d => d.ClaimId == claimId.Value);
        }

        if (customerId.HasValue)
        {
            query = query.Where(d => d.CustomerId == customerId.Value);
        }

        if (assignedVerifierUserId.HasValue)
        {
            query = query.Where(d => d.AssignedVerifierUserId == assignedVerifierUserId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var rawItems = await query
            .OrderByDescending(d => d.UploadedAt)
            .ThenByDescending(d => d.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(d => new
            {
                d.Id,
                d.ClaimId,
                ClaimNumber = d.Claim != null ? d.Claim.ClaimNumber : null,
                d.CustomerId,
                CustomerCode = d.Customer.CustomerCode,
                CustomerName = d.Customer.FullName,
                d.Category,
                d.OriginalFileName,
                d.ContentType,
                d.FileSizeBytes,
                d.Status,
                d.Version,
                d.AssignedVerifierUserId,
                d.UploadedAt,
                d.VerifiedAt
            })
            .ToListAsync(ct);

        var verifierIds = rawItems
            .Where(x => x.AssignedVerifierUserId.HasValue)
            .Select(x => x.AssignedVerifierUserId!.Value)
            .Distinct()
            .ToList();

        var verifierLookup = verifierIds.Count == 0
            ? new Dictionary<int, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => verifierIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var items = rawItems.Select(x => new DocumentListItemDto(
            x.Id,
            x.ClaimId,
            x.ClaimNumber,
            x.CustomerId,
            x.CustomerCode,
            x.CustomerName,
            x.Category,
            x.OriginalFileName,
            x.ContentType,
            x.FileSizeBytes,
            x.Status,
            x.Version,
            x.AssignedVerifierUserId,
            x.AssignedVerifierUserId.HasValue ? verifierLookup.GetValueOrDefault(x.AssignedVerifierUserId.Value) : null,
            x.UploadedAt,
            x.VerifiedAt)).ToList();

        return new PagedResult<DocumentListItemDto>(items, totalCount, safePage, safePageSize);
    }

    public async Task<DocumentDetailDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var doc = await _dbContext.ClaimDocuments
            .AsNoTracking()
            .Include(d => d.Customer)
            .Include(d => d.Claim)
            .Include(d => d.ChecklistItems)
            .FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new NotFoundException($"Document #{id} was not found.", "document_not_found");

        var accessLogs = await _dbContext.DocumentAccessLogs
            .AsNoTracking()
            .Where(a => a.DocumentId == id)
            .OrderByDescending(a => a.AccessedAt)
            .Take(30)
            .ToListAsync(ct);

        var userIds = new HashSet<int> { doc.UploadedByUserId };
        if (doc.AssignedVerifierUserId.HasValue) userIds.Add(doc.AssignedVerifierUserId.Value);
        foreach (var item in doc.ChecklistItems) userIds.Add(item.CheckedByUserId);
        foreach (var log in accessLogs) userIds.Add(log.AccessedByUserId);

        var userLookup = await _dbContext.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var checklistDtos = doc.ChecklistItems
            .OrderBy(c => c.CheckedAt)
            .Select(c => new DocumentChecklistItemDto(
                c.Id,
                c.CheckName,
                c.IsPassed,
                c.Notes,
                c.CheckedByUserId,
                userLookup.GetValueOrDefault(c.CheckedByUserId, $"User #{c.CheckedByUserId}"),
                c.CheckedAt))
            .ToList();

        var accessDtos = accessLogs
            .Select(a => new DocumentAccessHistoryDto(
                a.Id,
                a.AccessedByUserId,
                userLookup.GetValueOrDefault(a.AccessedByUserId, $"User #{a.AccessedByUserId}"),
                a.AccessType,
                a.IpAddress,
                a.AccessedAt))
            .ToList();

        return new DocumentDetailDto(
            doc.Id,
            doc.ClaimId,
            doc.Claim?.ClaimNumber,
            doc.CustomerId,
            doc.Customer.CustomerCode,
            doc.Customer.FullName,
            doc.Category,
            doc.OriginalFileName,
            doc.ContentType,
            doc.FileSizeBytes,
            doc.Sha256Checksum,
            doc.Status,
            doc.AssignedVerifierUserId,
            doc.AssignedVerifierUserId.HasValue ? userLookup.GetValueOrDefault(doc.AssignedVerifierUserId.Value) : null,
            doc.UploadedByUserId,
            userLookup.GetValueOrDefault(doc.UploadedByUserId, $"User #{doc.UploadedByUserId}"),
            doc.ReviewerComments,
            doc.RejectionReason,
            doc.Version,
            doc.ReplacesDocumentId,
            Convert.ToBase64String(doc.RowVersion),
            doc.UploadedAt,
            doc.VerifiedAt,
            checklistDtos,
            accessDtos);
    }

    public async Task<DocumentDetailDto> UploadAsync(
        UploadDocumentCommand command,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var customerExists = await _dbContext.Customers.AnyAsync(c => c.Id == command.CustomerId, ct);
        if (!customerExists)
        {
            throw new NotFoundException($"Customer #{command.CustomerId} was not found.", "customer_not_found");
        }

        if (command.ClaimId.HasValue)
        {
            var claim = await _dbContext.Claims
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == command.ClaimId.Value, ct)
                ?? throw new NotFoundException($"Claim #{command.ClaimId.Value} was not found.", "claim_not_found");

            if (claim.CustomerId != command.CustomerId)
            {
                throw new BusinessRuleException(
                    "Selected claim does not belong to the specified customer.",
                    "claim_customer_mismatch");
            }
        }

        var nextVersion = 1;
        if (command.ReplacesDocumentId.HasValue)
        {
            var prev = await _dbContext.ClaimDocuments
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.Id == command.ReplacesDocumentId.Value, ct)
                ?? throw new NotFoundException($"Original document #{command.ReplacesDocumentId.Value} was not found.", "document_not_found");

            if (prev.CustomerId != command.CustomerId)
            {
                throw new BusinessRuleException("Replacement document must belong to the same customer.", "document_customer_mismatch");
            }

            nextVersion = prev.Version + 1;
        }

        var safeFileName = DocumentFileValidator.SanitizeFileName(command.OriginalFileName);
        if (command.FileSizeBytes <= 0 || command.FileSizeBytes > DocumentFileValidator.MaxFileSizeBytes)
        {
            throw new BusinessRuleException(
                $"File size must be between 1 byte and {DocumentFileValidator.MaxFileSizeBytes / (1024 * 1024)} MB.",
                "invalid_file_size");
        }

        await using var buffered = new MemoryStream();
        await command.FileStream.CopyToAsync(buffered, ct);
        var bytes = buffered.ToArray();

        DocumentFileValidator.ValidateMetadataAndSignature(
            safeFileName,
            command.ContentType,
            bytes.LongLength,
            bytes.AsSpan(0, Math.Min(16, bytes.Length)));

        var checksum = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var now = DateTime.UtcNow;
        var ext = Path.GetExtension(safeFileName).ToLowerInvariant();
        var storageKey = $"{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{ext}";

        buffered.Position = 0;
        await _storageService.SaveAsync(storageKey, buffered, command.ContentType, ct);

        try
        {
            var document = new ClaimDocument
            {
                ClaimId = command.ClaimId,
                CustomerId = command.CustomerId,
                Category = command.Category,
                OriginalFileName = safeFileName,
                StorageKey = storageKey,
                ContentType = command.ContentType.Split(';')[0].Trim(),
                FileSizeBytes = bytes.LongLength,
                Sha256Checksum = checksum,
                Status = DocumentStatus.Received, // Never auto-mark as Verified upon upload
                UploadedByUserId = actorUserId,
                Version = nextVersion,
                ReplacesDocumentId = command.ReplacesDocumentId,
                UploadedAt = now
            };

            _dbContext.ClaimDocuments.Add(document);
            await _dbContext.SaveChangesAsync(ct);

            _dbContext.DocumentAccessLogs.Add(new DocumentAccessLog
            {
                DocumentId = document.Id,
                AccessedByUserId = actorUserId,
                AccessType = DocumentAccessType.Upload,
                IpAddress = ipAddress,
                AccessedAt = now
            });

            _dbContext.AuditLogs.Add(new AuditLog
            {
                UserId = actorUserId,
                Action = "DocumentUploaded",
                EntityType = "ClaimDocument",
                EntityId = document.Id.ToString(),
                NewValuesJson = JsonSerializer.Serialize(new
                {
                    document.OriginalFileName,
                    document.Category,
                    document.CustomerId,
                    document.ClaimId,
                    document.Version,
                    document.Sha256Checksum
                }),
                IpAddress = ipAddress,
                OccurredAt = now
            });

            await _dbContext.SaveChangesAsync(ct);
            return await GetByIdAsync(document.Id, ct);
        }
        catch
        {
            await _storageService.DeleteIfExistsAsync(storageKey, CancellationToken.None);
            throw;
        }
    }

    public async Task<DocumentDownloadResult> DownloadAsync(
        int id,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var doc = await _dbContext.ClaimDocuments
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new NotFoundException($"Document #{id} was not found.", "document_not_found");

        var stream = await _storageService.OpenReadAsync(doc.StorageKey, ct);

        _dbContext.DocumentAccessLogs.Add(new DocumentAccessLog
        {
            DocumentId = doc.Id,
            AccessedByUserId = actorUserId,
            AccessType = DocumentAccessType.Download,
            IpAddress = ipAddress,
            AccessedAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync(ct);

        return new DocumentDownloadResult(stream, doc.ContentType, doc.OriginalFileName);
    }

    public async Task<DocumentDetailDto> AssignVerifierAsync(
        int id,
        AssignDocumentVerifierRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var doc = await _dbContext.ClaimDocuments.FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new NotFoundException($"Document #{id} was not found.", "document_not_found");

        if (request.AssignedVerifierUserId.HasValue)
        {
            var validVerifier = await _dbContext.Users
                .AnyAsync(u => u.Id == request.AssignedVerifierUserId.Value && u.IsActive, ct);
            if (!validVerifier)
            {
                throw new BusinessRuleException("Selected verifier does not exist or is inactive.", "invalid_verifier");
            }
        }

        ApplyRowVersion(doc, request.RowVersion);
        doc.AssignedVerifierUserId = request.AssignedVerifierUserId;
        if (doc.Status == DocumentStatus.Received && request.AssignedVerifierUserId.HasValue)
        {
            doc.Status = DocumentStatus.UnderVerification;
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "DocumentVerifierAssigned",
            EntityType = "ClaimDocument",
            EntityId = doc.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { doc.AssignedVerifierUserId, doc.Status }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(doc.Id, ct);
    }

    public async Task<DocumentDetailDto> AddChecklistItemAsync(
        int id,
        UpsertChecklistItemRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var doc = await _dbContext.ClaimDocuments.FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new NotFoundException($"Document #{id} was not found.", "document_not_found");

        var now = DateTime.UtcNow;
        _dbContext.DocumentChecklistItems.Add(new DocumentChecklistItem
        {
            DocumentId = doc.Id,
            CheckName = request.CheckName.Trim(),
            IsPassed = request.IsPassed,
            Notes = request.Notes?.Trim(),
            CheckedByUserId = actorUserId,
            CheckedAt = now
        });

        if (doc.Status == DocumentStatus.Received)
        {
            doc.Status = DocumentStatus.UnderVerification;
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "DocumentChecklistItemAdded",
            EntityType = "ClaimDocument",
            EntityId = doc.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { request.CheckName, request.IsPassed }),
            IpAddress = ipAddress,
            OccurredAt = now
        });

        await _dbContext.SaveChangesAsync(ct);
        return await GetByIdAsync(doc.Id, ct);
    }

    public async Task<DocumentDetailDto> VerifyAsync(
        int id,
        VerifyDocumentRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        if (request.TargetStatus is not (
            DocumentStatus.UnderVerification or
            DocumentStatus.Verified or
            DocumentStatus.Rejected or
            DocumentStatus.ReplacementRequired))
        {
            throw new BusinessRuleException(
                $"Invalid verification target status '{request.TargetStatus}'.",
                "invalid_document_status");
        }

        var doc = await _dbContext.ClaimDocuments
            .Include(d => d.ChecklistItems)
            .FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new NotFoundException($"Document #{id} was not found.", "document_not_found");

        if (request.TargetStatus is DocumentStatus.Rejected or DocumentStatus.ReplacementRequired
            && string.IsNullOrWhiteSpace(request.RejectionReason))
        {
            throw new BusinessRuleException(
                "A rejection or replacement reason is required.",
                "rejection_reason_required");
        }

        if (request.TargetStatus == DocumentStatus.Verified)
        {
            if (doc.ChecklistItems.Count == 0)
            {
                throw new BusinessRuleException(
                    "Complete at least one review checklist item before marking a document as Verified.",
                    "checklist_required_for_verification");
            }

            if (doc.ChecklistItems.Any(i => !i.IsPassed))
            {
                throw new BusinessRuleException(
                    "Cannot mark document as Verified while one or more checklist items failed.",
                    "failed_checklist_items_present");
            }
        }

        ApplyRowVersion(doc, request.RowVersion);

        var now = DateTime.UtcNow;
        var oldStatus = doc.Status;
        doc.Status = request.TargetStatus;
        doc.ReviewerComments = request.ReviewerComments?.Trim();
        doc.RejectionReason = request.TargetStatus is DocumentStatus.Rejected or DocumentStatus.ReplacementRequired
            ? request.RejectionReason?.Trim()
            : null;
        doc.VerifiedAt = request.TargetStatus == DocumentStatus.Verified ? now : null;

        _dbContext.DocumentAccessLogs.Add(new DocumentAccessLog
        {
            DocumentId = doc.Id,
            AccessedByUserId = actorUserId,
            AccessType = DocumentAccessType.StatusChange,
            IpAddress = ipAddress,
            AccessedAt = now
        });

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "DocumentVerificationUpdated",
            EntityType = "ClaimDocument",
            EntityId = doc.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(new { Status = oldStatus }),
            NewValuesJson = JsonSerializer.Serialize(new { doc.Status, doc.ReviewerComments, doc.RejectionReason }),
            IpAddress = ipAddress,
            OccurredAt = now
        });

        await SaveWithConcurrencyCheckAsync(ct);
        return await GetByIdAsync(doc.Id, ct);
    }

    private void ApplyRowVersion(ClaimDocument doc, string rowVersionBase64)
    {
        try
        {
            var bytes = Convert.FromBase64String(rowVersionBase64);
            _dbContext.Entry(doc).Property(d => d.RowVersion).OriginalValue = bytes;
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
                "This document was modified by another reviewer. Reload and try again.",
                "concurrency_conflict");
        }
    }
}
