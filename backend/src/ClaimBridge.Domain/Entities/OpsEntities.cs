using ClaimBridge.Domain.Enums;

namespace ClaimBridge.Domain.Entities;

public sealed class ClaimDocument
{
    public int Id { get; set; }
    public int? ClaimId { get; set; }
    public int CustomerId { get; set; }
    public DocumentCategory Category { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string Sha256Checksum { get; set; } = string.Empty;
    public DocumentStatus Status { get; set; } = DocumentStatus.Received;
    public int? AssignedVerifierUserId { get; set; }
    public int UploadedByUserId { get; set; }
    public string? ReviewerComments { get; set; }
    public string? RejectionReason { get; set; }
    public int Version { get; set; } = 1;
    public int? ReplacesDocumentId { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public DateTime? VerifiedAt { get; set; }

    public Claim? Claim { get; set; }
    public Customer Customer { get; set; } = null!;
    public ClaimDocument? ReplacesDocument { get; set; }
    public ICollection<DocumentChecklistItem> ChecklistItems { get; set; } = new List<DocumentChecklistItem>();
}

public sealed class DocumentChecklistItem
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public string CheckName { get; set; } = string.Empty;
    public bool IsPassed { get; set; }
    public string? Notes { get; set; }
    public int CheckedByUserId { get; set; }
    public DateTime CheckedAt { get; set; } = DateTime.UtcNow;

    public ClaimDocument Document { get; set; } = null!;
}

public sealed class OperationalCase
{
    public int Id { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public int? ClaimId { get; set; }
    public int? CustomerId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty;
    public CasePriority Priority { get; set; } = CasePriority.Medium;
    public CaseStatus Status { get; set; } = CaseStatus.Open;
    public int? AssignedToUserId { get; set; }
    public int? EscalatedToUserId { get; set; }
    public int CreatedByUserId { get; set; }
    public DateTime? DueDate { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Claim? Claim { get; set; }
    public Customer? Customer { get; set; }
    public ICollection<CaseComment> Comments { get; set; } = new List<CaseComment>();
}

public sealed class CaseComment
{
    public int Id { get; set; }
    public int CaseId { get; set; }
    public int AuthorUserId { get; set; }
    public bool IsInternal { get; set; } = true;
    public string CommentText { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public OperationalCase Case { get; set; } = null!;
}

public sealed class ClaimApproval
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public int ReviewerUserId { get; set; }
    public ApprovalDecision Decision { get; set; }
    public decimal? DecisionAmount { get; set; }
    public string MandatoryReason { get; set; } = string.Empty;
    public DateTime DecidedAt { get; set; } = DateTime.UtcNow;

    public Claim Claim { get; set; } = null!;
}

public sealed class SupportTicket
{
    public int Id { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public int? ClaimId { get; set; }
    public TicketCategory Category { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    public TicketStatus Status { get; set; } = TicketStatus.New;
    public int? AssignedToUserId { get; set; }
    public int CreatedByUserId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ResolutionNotes { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }

    public Customer Customer { get; set; } = null!;
    public Claim? Claim { get; set; }
    public ICollection<TicketMessage> Messages { get; set; } = new List<TicketMessage>();
}

public sealed class TicketMessage
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public int? AuthorUserId { get; set; }
    public TicketSenderType SenderType { get; set; } = TicketSenderType.Employee;
    public bool IsInternal { get; set; }
    public string MessageBody { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public SupportTicket Ticket { get; set; } = null!;
}
