using ClaimBridge.Domain.Entities;
using ClaimBridge.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimBridge.Infrastructure.Persistence.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers", "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CustomerCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(32).IsRequired();
        builder.Property(x => x.AddressLine).HasMaxLength(250);
        builder.Property(x => x.City).HasMaxLength(100);
        builder.Property(x => x.State).HasMaxLength(100);
        builder.Property(x => x.PostalCode).HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.KycStatus).HasConversion<string>().HasMaxLength(32).IsRequired();

        builder.HasIndex(x => x.CustomerCode).IsUnique();
        builder.HasIndex(x => x.Email);
        builder.HasIndex(x => x.Status);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InsurancePolicyConfiguration : IEntityTypeConfiguration<InsurancePolicy>
{
    public void Configure(EntityTypeBuilder<InsurancePolicy> builder)
    {
        builder.ToTable("InsurancePolicies", "core", t =>
        {
            t.HasCheckConstraint("CK_InsurancePolicies_Amounts", "[CoverageAmount] >= 0 AND [PremiumAmount] >= 0");
            t.HasCheckConstraint("CK_InsurancePolicies_Dates", "[ExpiryDate] > [StartDate]");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.PolicyNumber).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.PlanName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.CoverageAmount).HasColumnType("decimal(18,2)").IsRequired();
        builder.Property(x => x.PremiumAmount).HasColumnType("decimal(18,2)").IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.PolicyNumber).IsUnique();
        builder.HasIndex(x => new { x.CustomerId, x.Status });
        builder.HasIndex(x => x.ExpiryDate);

        builder.HasOne(x => x.Customer)
            .WithMany(c => c.Policies)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ClaimConfiguration : IEntityTypeConfiguration<Claim>
{
    public void Configure(EntityTypeBuilder<Claim> builder)
    {
        builder.ToTable("Claims", "core", t =>
        {
            t.HasCheckConstraint("CK_Claims_ClaimedAmount", "[ClaimedAmount] > 0");
            t.HasCheckConstraint("CK_Claims_ApprovedAmount", "[ApprovedAmount] IS NULL OR [ApprovedAmount] >= 0");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ClaimNumber).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.ClaimedAmount).HasColumnType("decimal(18,2)").IsRequired();
        builder.Property(x => x.ApprovedAmount).HasColumnType("decimal(18,2)");
        builder.Property(x => x.Priority).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.ClaimNumber).IsUnique();
        builder.HasIndex(x => new { x.Status, x.Priority });
        builder.HasIndex(x => x.AssignedToUserId);
        builder.HasIndex(x => x.CustomerId);
        builder.HasIndex(x => x.PolicyId);
        builder.HasIndex(x => x.SubmittedAt);

        builder.HasOne(x => x.Customer)
            .WithMany(c => c.Claims)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Policy)
            .WithMany(p => p.Claims)
            .HasForeignKey(x => x.PolicyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.AssignedToUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ClaimStatusHistoryConfiguration : IEntityTypeConfiguration<ClaimStatusHistory>
{
    public void Configure(EntityTypeBuilder<ClaimStatusHistory> builder)
    {
        builder.ToTable("ClaimStatusHistory", "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500);

        builder.HasIndex(x => new { x.ClaimId, x.ChangedAt });

        builder.HasOne(x => x.Claim)
            .WithMany(c => c.StatusHistory)
            .HasForeignKey(x => x.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
