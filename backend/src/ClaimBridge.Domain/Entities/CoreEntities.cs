using ClaimBridge.Domain.Enums;

namespace ClaimBridge.Domain.Entities;

public sealed class Customer
{
    public int Id { get; set; }
    public string CustomerCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? AddressLine { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public CustomerStatus Status { get; set; } = CustomerStatus.Active;
    public KycStatus KycStatus { get; set; } = KycStatus.Pending;
    public int CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<InsurancePolicy> Policies { get; set; } = new List<InsurancePolicy>();
    public ICollection<Claim> Claims { get; set; } = new List<Claim>();
}

public sealed class InsurancePolicy
{
    public int Id { get; set; }
    public string PolicyNumber { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public PolicyCategory Category { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public decimal CoverageAmount { get; set; }
    public decimal PremiumAmount { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime ExpiryDate { get; set; }
    public PolicyStatus Status { get; set; } = PolicyStatus.Active;
    public int CreatedByUserId { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Customer Customer { get; set; } = null!;
    public ICollection<Claim> Claims { get; set; } = new List<Claim>();
}

public sealed class Claim
{
    public int Id { get; set; }
    public string ClaimNumber { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public int PolicyId { get; set; }
    public int? AssignedToUserId { get; set; }
    public int CreatedByUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime IncidentDate { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public decimal ClaimedAmount { get; set; }
    public decimal? ApprovedAmount { get; set; }
    public ClaimPriority Priority { get; set; } = ClaimPriority.Medium;
    public ClaimStatus Status { get; set; } = ClaimStatus.Draft;
    public DateTime? ClosedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Customer Customer { get; set; } = null!;
    public InsurancePolicy Policy { get; set; } = null!;
    public ICollection<ClaimStatusHistory> StatusHistory { get; set; } = new List<ClaimStatusHistory>();
    public ICollection<ClaimDocument> Documents { get; set; } = new List<ClaimDocument>();
    public ICollection<ClaimApproval> Approvals { get; set; } = new List<ClaimApproval>();
}

public sealed class ClaimStatusHistory
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public ClaimStatus FromStatus { get; set; }
    public ClaimStatus ToStatus { get; set; }
    public int ChangedByUserId { get; set; }
    public string? Reason { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    public Claim Claim { get; set; } = null!;
}
