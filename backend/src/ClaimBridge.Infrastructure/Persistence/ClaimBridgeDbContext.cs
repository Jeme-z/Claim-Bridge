using System.Reflection;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Persistence;

public sealed class ClaimBridgeDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, int>
{
    public ClaimBridgeDbContext(DbContextOptions<ClaimBridgeDbContext> options)
        : base(options)
    {
    }

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<InsurancePolicy> InsurancePolicies => Set<InsurancePolicy>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<ClaimStatusHistory> ClaimStatusHistory => Set<ClaimStatusHistory>();

    public DbSet<ClaimDocument> ClaimDocuments => Set<ClaimDocument>();
    public DbSet<DocumentChecklistItem> DocumentChecklistItems => Set<DocumentChecklistItem>();
    public DbSet<OperationalCase> OperationalCases => Set<OperationalCase>();
    public DbSet<CaseComment> CaseComments => Set<CaseComment>();
    public DbSet<ClaimApproval> ClaimApprovals => Set<ClaimApproval>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<TicketMessage> TicketMessages => Set<TicketMessage>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<DocumentAccessLog> DocumentAccessLogs => Set<DocumentAccessLog>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
        configurationBuilder.Properties<DateTime>().HaveColumnType("datetime2(3)");
        configurationBuilder.Properties<DateTime?>().HaveColumnType("datetime2(3)");
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>().ToTable("AspNetUsers", "auth");
        builder.Entity<ApplicationRole>().ToTable("AspNetRoles", "auth");
        builder.Entity<IdentityUserRole<int>>().ToTable("AspNetUserRoles", "auth");
        builder.Entity<IdentityUserClaim<int>>().ToTable("AspNetUserClaims", "auth");
        builder.Entity<IdentityRoleClaim<int>>().ToTable("AspNetRoleClaims", "auth");
        builder.Entity<IdentityUserLogin<int>>().ToTable("AspNetUserLogins", "auth");
        builder.Entity<IdentityUserToken<int>>().ToTable("AspNetUserTokens", "auth");

        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceAuditImmutability();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceAuditImmutability();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnforceAuditImmutability()
    {
        var hasTamperedAuditRecord = ChangeTracker.Entries()
            .Any(e =>
                (e.Entity is Domain.Entities.AuditLog ||
                 e.Entity is Domain.Entities.DocumentAccessLog ||
                 e.Entity is Domain.Entities.ClaimStatusHistory ||
                 e.Entity is Domain.Entities.ClaimApproval) &&
                e.State is EntityState.Modified or EntityState.Deleted);

        if (hasTamperedAuditRecord)
        {
            throw new BusinessRuleException(
                "Audit and compliance history records are append-only and cannot be modified or deleted.",
                "audit_record_immutable");
        }
    }
}
