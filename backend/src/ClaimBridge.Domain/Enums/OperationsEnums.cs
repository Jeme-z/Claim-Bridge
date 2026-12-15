namespace ClaimBridge.Domain.Enums;

public enum CustomerStatus
{
    Active = 1,
    Inactive = 2,
    Suspended = 3
}

public enum KycStatus
{
    Pending = 1,
    Verified = 2,
    Rejected = 3
}

public enum PolicyCategory
{
    Motor = 1,
    Health = 2,
    Property = 3,
    Travel = 4
}

public enum PolicyStatus
{
    Active = 1,
    Expired = 2,
    Cancelled = 3,
    Lapsed = 4
}

public enum ClaimPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum ClaimStatus
{
    Draft = 1,
    Submitted = 2,
    AwaitingDocuments = 3,
    UnderReview = 4,
    VerificationPending = 5,
    ApprovalPending = 6,
    Approved = 7,
    Rejected = 8,
    Closed = 9
}

public enum DocumentCategory
{
    PolicyCopy = 1,
    ClaimForm = 2,
    MedicalBill = 3,
    PoliceReport = 4,
    RepairEstimate = 5,
    KycProof = 6,
    Other = 7
}

public enum DocumentStatus
{
    Pending = 1,
    Received = 2,
    UnderVerification = 3,
    Verified = 4,
    Rejected = 5,
    ReplacementRequired = 6
}

public enum CasePriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum CaseStatus
{
    Open = 1,
    InProgress = 2,
    Escalated = 3,
    OnHold = 4,
    Resolved = 5,
    Closed = 6
}

public enum ApprovalDecision
{
    Approved = 1,
    Rejected = 2,
    ReturnedForReview = 3
}

public enum TicketCategory
{
    ClaimInquiry = 1,
    PolicyUpdate = 2,
    DocumentHelp = 3,
    Billing = 4,
    Complaint = 5,
    General = 6
}

public enum TicketPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Urgent = 4
}

public enum TicketStatus
{
    New = 1,
    Assigned = 2,
    InProgress = 3,
    WaitingOnCustomer = 4,
    Resolved = 5,
    Closed = 6
}

public enum TicketSenderType
{
    Employee = 1,
    CustomerSimulated = 2
}

public enum DocumentAccessType
{
    View = 1,
    Download = 2,
    Upload = 3,
    StatusChange = 4
}
