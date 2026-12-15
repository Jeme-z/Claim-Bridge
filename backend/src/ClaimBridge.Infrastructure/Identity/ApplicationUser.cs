using ClaimBridge.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace ClaimBridge.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<int>
{
    public string EmployeeCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public int? DepartmentId { get; set; }
    public string JobTitle { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    public Department? Department { get; set; }
}

public sealed class ApplicationRole : IdentityRole<int>
{
    public string? Description { get; set; }
}
