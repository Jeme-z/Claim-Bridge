using ClaimBridge.Domain.Entities;
using ClaimBridge.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimBridge.Infrastructure.Persistence.Configurations;

public sealed class ClaimDocumentConfiguration : IEntityTypeConfiguration<ClaimDocument>
{
    public void Configure(EntityTypeBuilder<ClaimDocument> builder)
    {
        builder.ToTable("ClaimDocuments", "ops", t =>
        {
            t.HasCheckConstraint("CK_ClaimDocuments_FileSizeBytes", "[FileSizeBytes] > 0");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.StorageKey).HasMaxLength(300).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Sha256Checksum).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.ReviewerComments).HasMaxLength(1000);
        builder.Property(x => x.RejectionReason).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.StorageKey).IsUnique();
        builder.HasIndex(x => new { x.Status, x.AssignedVerifierUserId });
        builder.HasIndex(x => x.ClaimId);
        builder.HasIndex(x => x.CustomerId);

        builder.HasOne(x => x.Claim)
            .WithMany(c => c.Documents)
            .HasForeignKey(x => x.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Customer)
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ReplacesDocument)
            .WithMany()
            .HasForeignKey(x => x.ReplacesDocumentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.AssignedVerifierUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DocumentChecklistItemConfiguration : IEntityTypeConfiguration<DocumentChecklistItem>
{
    public void Configure(EntityTypeBuilder<DocumentChecklistItem> builder)
    {
        builder.ToTable("DocumentChecklistItems", "ops");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CheckName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(500);

        builder.HasIndex(x => x.DocumentId);

        builder.HasOne(x => x.Document)
            .WithMany(d => d.ChecklistItems)
            .HasForeignKey(x => x.DocumentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CheckedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OperationalCaseConfiguration : IEntityTypeConfiguration<OperationalCase>
{
    public void Configure(EntityTypeBuilder<OperationalCase> builder)
    {
        builder.ToTable("OperationalCases", "ops");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CaseNumber).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.Category).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Priority).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.CaseNumber).IsUnique();
        builder.HasIndex(x => new { x.Status, x.AssignedToUserId });
        builder.HasIndex(x => x.DueDate);

        builder.HasOne(x => x.Claim)
            .WithMany()
            .HasForeignKey(x => x.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Customer)
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.AssignedToUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.EscalatedToUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CaseCommentConfiguration : IEntityTypeConfiguration<CaseComment>
{
    public void Configure(EntityTypeBuilder<CaseComment> builder)
    {
        builder.ToTable("CaseComments", "ops");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CommentText).HasMaxLength(2000).IsRequired();
        builder.HasIndex(x => new { x.CaseId, x.CreatedAt });

        builder.HasOne(x => x.Case)
            .WithMany(c => c.Comments)
            .HasForeignKey(x => x.CaseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ClaimApprovalConfiguration : IEntityTypeConfiguration<ClaimApproval>
{
    public void Configure(EntityTypeBuilder<ClaimApproval> builder)
    {
        builder.ToTable("ClaimApprovals", "ops", t =>
        {
            t.HasCheckConstraint("CK_ClaimApprovals_DecisionAmount", "[DecisionAmount] IS NULL OR [DecisionAmount] >= 0");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Decision).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.DecisionAmount).HasColumnType("decimal(18,2)");
        builder.Property(x => x.MandatoryReason).HasMaxLength(1000).IsRequired();

        builder.HasIndex(x => new { x.ClaimId, x.DecidedAt });

        builder.HasOne(x => x.Claim)
            .WithMany(c => c.Approvals)
            .HasForeignKey(x => x.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ReviewerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
{
    public void Configure(EntityTypeBuilder<SupportTicket> builder)
    {
        builder.ToTable("SupportTickets", "ops");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TicketNumber).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Priority).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Subject).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.ResolutionNotes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.TicketNumber).IsUnique();
        builder.HasIndex(x => new { x.Status, x.AssignedToUserId });
        builder.HasIndex(x => x.CustomerId);

        builder.HasOne(x => x.Customer)
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Claim)
            .WithMany()
            .HasForeignKey(x => x.ClaimId)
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

public sealed class TicketMessageConfiguration : IEntityTypeConfiguration<TicketMessage>
{
    public void Configure(EntityTypeBuilder<TicketMessage> builder)
    {
        builder.ToTable("TicketMessages", "ops");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.SenderType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.MessageBody).HasMaxLength(2000).IsRequired();

        builder.HasIndex(x => new { x.TicketId, x.CreatedAt });

        builder.HasOne(x => x.Ticket)
            .WithMany(t => t.Messages)
            .HasForeignKey(x => x.TicketId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
