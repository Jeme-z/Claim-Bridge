using System.Security.Cryptography;
using System.Text;
using ClaimBridge.Application.Documents;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClaimBridge.Infrastructure.Persistence;

internal static class DemoOperationsSeeder
{
    public static async Task SeedAsync(
        ClaimBridgeDbContext dbContext,
        IDocumentStorageService? storageService,
        ILogger logger,
        CancellationToken ct = default)
    {
        if (await dbContext.Customers.AnyAsync(ct))
        {
            return;
        }

        var users = await dbContext.Users
            .AsNoTracking()
            .ToDictionaryAsync(u => u.Email ?? string.Empty, u => u.Id, StringComparer.OrdinalIgnoreCase, ct);

        if (!users.TryGetValue("admin@abcassurance.local", out var adminId) ||
            !users.TryGetValue("manager@abcassurance.local", out var managerId) ||
            !users.TryGetValue("claims@abcassurance.local", out var claimsId) ||
            !users.TryGetValue("docs@abcassurance.local", out var docsId) ||
            !users.TryGetValue("kyc@abcassurance.local", out var kycId) ||
            !users.TryGetValue("backoffice@abcassurance.local", out var backOfficeId) ||
            !users.TryGetValue("finance@abcassurance.local", out var financeId) ||
            !users.TryGetValue("support@abcassurance.local", out var supportId))
        {
            return;
        }

        var now = DateTime.UtcNow;

        // 1. Fictional Policyholders (ABC Assurance Services Pvt. Ltd.)
        var customers = new List<Customer>
        {
            new()
            {
                CustomerCode = "CUST-2026-0001",
                FullName = "Aarav Kulkarni",
                Email = "aarav.kulkarni@demo.claimbridge.local",
                Phone = "+91-9000010001",
                AddressLine = "14 Baner Pashan Link Road",
                City = "Pune",
                State = "Maharashtra",
                PostalCode = "411045",
                Status = CustomerStatus.Active,
                KycStatus = KycStatus.Verified,
                CreatedByUserId = kycId,
                CreatedAt = now.AddDays(-75),
                UpdatedAt = now.AddDays(-10)
            },
            new()
            {
                CustomerCode = "CUST-2026-0002",
                FullName = "Meera Natarajan",
                Email = "meera.natarajan@demo.claimbridge.local",
                Phone = "+91-9000010002",
                AddressLine = "28 Adyar Canal Bank Road",
                City = "Chennai",
                State = "Tamil Nadu",
                PostalCode = "600020",
                Status = CustomerStatus.Active,
                KycStatus = KycStatus.Verified,
                CreatedByUserId = kycId,
                CreatedAt = now.AddDays(-68),
                UpdatedAt = now.AddDays(-5)
            },
            new()
            {
                CustomerCode = "CUST-2026-0003",
                FullName = "Rohan Chatterjee",
                Email = "rohan.chatterjee@demo.claimbridge.local",
                Phone = "+91-9000010003",
                AddressLine = "92 Salt Lake Sector V",
                City = "Kolkata",
                State = "West Bengal",
                PostalCode = "700091",
                Status = CustomerStatus.Active,
                KycStatus = KycStatus.Verified,
                CreatedByUserId = adminId,
                CreatedAt = now.AddDays(-54),
                UpdatedAt = now.AddDays(-4)
            },
            new()
            {
                CustomerCode = "CUST-2026-0004",
                FullName = "Divya Bansal",
                Email = "divya.bansal@demo.claimbridge.local",
                Phone = "+91-9000010004",
                AddressLine = "7B Golf Course Extension",
                City = "Gurugram",
                State = "Haryana",
                PostalCode = "122018",
                Status = CustomerStatus.Active,
                KycStatus = KycStatus.Pending,
                CreatedByUserId = supportId,
                CreatedAt = now.AddDays(-35),
                UpdatedAt = now.AddDays(-2)
            },
            new()
            {
                CustomerCode = "CUST-2026-0005",
                FullName = "Suresh Gopinath",
                Email = "suresh.gopinath@demo.claimbridge.local",
                Phone = "+91-9000010005",
                AddressLine = "103 Indiranagar 12th Main",
                City = "Bengaluru",
                State = "Karnataka",
                PostalCode = "560038",
                Status = CustomerStatus.Active,
                KycStatus = KycStatus.Verified,
                CreatedByUserId = kycId,
                CreatedAt = now.AddDays(-25),
                UpdatedAt = now.AddDays(-1)
            },
            new()
            {
                CustomerCode = "CUST-2026-0006",
                FullName = "Kavita Joshi",
                Email = "kavita.joshi@demo.claimbridge.local",
                Phone = "+91-9000010006",
                AddressLine = "19 C-Scheme Ashok Marg",
                City = "Jaipur",
                State = "Rajasthan",
                PostalCode = "302001",
                Status = CustomerStatus.Inactive,
                KycStatus = KycStatus.Verified,
                CreatedByUserId = adminId,
                CreatedAt = now.AddDays(-95),
                UpdatedAt = now.AddDays(-20)
            }
        };

        dbContext.Customers.AddRange(customers);
        await dbContext.SaveChangesAsync(ct);

        // 2. Policies across all 4 categories (Motor, Health, Property, Travel)
        var policies = new List<InsurancePolicy>
        {
            new()
            {
                PolicyNumber = "POL-MTR-2026-1001",
                CustomerId = customers[0].Id,
                Category = PolicyCategory.Motor,
                PlanName = "Comprehensive Motor Shield",
                CoverageAmount = 650000.00m,
                PremiumAmount = 16800.00m,
                StartDate = now.Date.AddMonths(-8),
                ExpiryDate = now.Date.AddMonths(4),
                Status = PolicyStatus.Active,
                CreatedByUserId = adminId,
                CreatedAt = now.AddDays(-70),
                UpdatedAt = now.AddDays(-70)
            },
            new()
            {
                PolicyNumber = "POL-HLT-2026-1002",
                CustomerId = customers[1].Id,
                Category = PolicyCategory.Health,
                PlanName = "Family Floater Health Assure",
                CoverageAmount = 1000000.00m,
                PremiumAmount = 24500.00m,
                StartDate = now.Date.AddMonths(-6),
                ExpiryDate = now.Date.AddMonths(6),
                Status = PolicyStatus.Active,
                CreatedByUserId = adminId,
                CreatedAt = now.AddDays(-60),
                UpdatedAt = now.AddDays(-60)
            },
            new()
            {
                PolicyNumber = "POL-PRP-2026-1003",
                CustomerId = customers[2].Id,
                Category = PolicyCategory.Property,
                PlanName = "Home Structure & Contents Cover",
                CoverageAmount = 2500000.00m,
                PremiumAmount = 19200.00m,
                StartDate = now.Date.AddMonths(-5),
                ExpiryDate = now.Date.AddMonths(7),
                Status = PolicyStatus.Active,
                CreatedByUserId = adminId,
                CreatedAt = now.AddDays(-50),
                UpdatedAt = now.AddDays(-50)
            },
            new()
            {
                PolicyNumber = "POL-TRV-2026-1004",
                CustomerId = customers[3].Id,
                Category = PolicyCategory.Travel,
                PlanName = "Global Business Travel Secure",
                CoverageAmount = 300000.00m,
                PremiumAmount = 4850.00m,
                StartDate = now.Date.AddMonths(-2),
                ExpiryDate = now.Date.AddMonths(10),
                Status = PolicyStatus.Active,
                CreatedByUserId = adminId,
                CreatedAt = now.AddDays(-32),
                UpdatedAt = now.AddDays(-32)
            },
            new()
            {
                PolicyNumber = "POL-MTR-2026-1005",
                CustomerId = customers[4].Id,
                Category = PolicyCategory.Motor,
                PlanName = "Zero Depreciation Auto Plus",
                CoverageAmount = 800000.00m,
                PremiumAmount = 21400.00m,
                StartDate = now.Date.AddMonths(-4),
                ExpiryDate = now.Date.AddMonths(8),
                Status = PolicyStatus.Active,
                CreatedByUserId = adminId,
                CreatedAt = now.AddDays(-24),
                UpdatedAt = now.AddDays(-24)
            },
            new()
            {
                PolicyNumber = "POL-HLT-2026-1006",
                CustomerId = customers[0].Id,
                Category = PolicyCategory.Health,
                PlanName = "Critical Illness Rider Plan",
                CoverageAmount = 500000.00m,
                PremiumAmount = 11200.00m,
                StartDate = now.Date.AddMonths(-3),
                ExpiryDate = now.Date.AddMonths(9),
                Status = PolicyStatus.Active,
                CreatedByUserId = adminId,
                CreatedAt = now.AddDays(-20),
                UpdatedAt = now.AddDays(-20)
            },
            new()
            {
                PolicyNumber = "POL-PRP-2025-0901",
                CustomerId = customers[5].Id,
                Category = PolicyCategory.Property,
                PlanName = "Residential Fire Basic",
                CoverageAmount = 1200000.00m,
                PremiumAmount = 8900.00m,
                StartDate = now.Date.AddMonths(-14),
                ExpiryDate = now.Date.AddMonths(-2),
                Status = PolicyStatus.Expired,
                CreatedByUserId = adminId,
                CreatedAt = now.AddDays(-90),
                UpdatedAt = now.AddDays(-15)
            }
        };

        dbContext.InsurancePolicies.AddRange(policies);
        await dbContext.SaveChangesAsync(ct);

        // 3. Claims spanning lifecycle stages & multiple months for dashboard trends
        var claims = new List<Claim>
        {
            new()
            {
                ClaimNumber = "CLM-2026-0001",
                CustomerId = customers[0].Id,
                PolicyId = policies[0].Id,
                AssignedToUserId = claimsId,
                CreatedByUserId = claimsId,
                Title = "Front Fender & Headlamp Impact Repair",
                Description = "Cashless garage claim following expressway guardrail scrape.",
                IncidentDate = now.Date.AddDays(-48),
                SubmittedAt = now.AddDays(-47),
                ClaimedAmount = 52400.00m,
                ApprovedAmount = 48900.00m,
                Priority = ClaimPriority.High,
                Status = ClaimStatus.Closed,
                ClosedAt = now.AddDays(-44),
                CreatedAt = now.AddDays(-47),
                UpdatedAt = now.AddDays(-44)
            },
            new()
            {
                ClaimNumber = "CLM-2026-0002",
                CustomerId = customers[1].Id,
                PolicyId = policies[1].Id,
                AssignedToUserId = claimsId,
                CreatedByUserId = claimsId,
                Title = "Inpatient Orthopedic Surgery Reimbursement",
                Description = "Three-day hospitalization and diagnostic imaging bills.",
                IncidentDate = now.Date.AddDays(-34),
                SubmittedAt = now.AddDays(-33),
                ClaimedAmount = 148000.00m,
                ApprovedAmount = 136500.00m,
                Priority = ClaimPriority.High,
                Status = ClaimStatus.Approved,
                CreatedAt = now.AddDays(-33),
                UpdatedAt = now.AddDays(-30)
            },
            new()
            {
                ClaimNumber = "CLM-2026-0003",
                CustomerId = customers[3].Id,
                PolicyId = policies[3].Id,
                AssignedToUserId = claimsId,
                CreatedByUserId = claimsId,
                Title = "Unscheduled Trip Cancellation Reimbursement",
                Description = "Claim submitted for optional itinerary change outside covered perils.",
                IncidentDate = now.Date.AddDays(-22),
                SubmittedAt = now.AddDays(-21),
                ClaimedAmount = 38500.00m,
                Priority = ClaimPriority.Medium,
                Status = ClaimStatus.Rejected,
                ClosedAt = now.AddDays(-18),
                CreatedAt = now.AddDays(-21),
                UpdatedAt = now.AddDays(-18)
            },
            new()
            {
                ClaimNumber = "CLM-2026-0004",
                CustomerId = customers[2].Id,
                PolicyId = policies[2].Id,
                AssignedToUserId = claimsId,
                CreatedByUserId = claimsId,
                Title = "Electrical Short-Circuit Kitchen Cabinetry Damage",
                Description = "Surveyor assessment completed; contractor estimate awaiting manager payout approval.",
                IncidentDate = now.Date.AddDays(-10),
                SubmittedAt = now.AddDays(-9),
                ClaimedAmount = 94000.00m,
                Priority = ClaimPriority.Critical,
                Status = ClaimStatus.ApprovalPending,
                CreatedAt = now.AddDays(-9),
                UpdatedAt = now.AddDays(-2)
            },
            new()
            {
                ClaimNumber = "CLM-2026-0005",
                CustomerId = customers[4].Id,
                PolicyId = policies[4].Id,
                AssignedToUserId = claimsId,
                CreatedByUserId = claimsId,
                Title = "Windshield Crack & Rain Sensor Replacement",
                Description = "Awaiting final workshop GST invoice stamp verification.",
                IncidentDate = now.Date.AddDays(-6),
                SubmittedAt = now.AddDays(-5),
                ClaimedAmount = 29500.00m,
                Priority = ClaimPriority.Medium,
                Status = ClaimStatus.VerificationPending,
                CreatedAt = now.AddDays(-5),
                UpdatedAt = now.AddDays(-1)
            },
            new()
            {
                ClaimNumber = "CLM-2026-0006",
                CustomerId = customers[0].Id,
                PolicyId = policies[5].Id,
                AssignedToUserId = claimsId,
                CreatedByUserId = claimsId,
                Title = "Cardiac Diagnostic Follow-Up Claim",
                Description = "Under executive review for itemized lab test breakdown.",
                IncidentDate = now.Date.AddDays(-4),
                SubmittedAt = now.AddDays(-3),
                ClaimedAmount = 41200.00m,
                Priority = ClaimPriority.High,
                Status = ClaimStatus.UnderReview,
                CreatedAt = now.AddDays(-3),
                UpdatedAt = now.AddDays(-1)
            },
            new()
            {
                ClaimNumber = "CLM-2026-0007",
                CustomerId = customers[1].Id,
                PolicyId = policies[1].Id,
                AssignedToUserId = claimsId,
                CreatedByUserId = claimsId,
                Title = "Outpatient Physiotherapy Post-Discharge Claim",
                Description = "Waiting for clearer stamped discharge summary upload from policyholder.",
                IncidentDate = now.Date.AddDays(-3),
                SubmittedAt = now.AddDays(-2),
                ClaimedAmount = 18900.00m,
                Priority = ClaimPriority.Low,
                Status = ClaimStatus.AwaitingDocuments,
                CreatedAt = now.AddDays(-2),
                UpdatedAt = now.AddDays(-1)
            }
        };

        dbContext.Claims.AddRange(claims);
        await dbContext.SaveChangesAsync(ct);

        dbContext.ClaimStatusHistory.AddRange(
            new ClaimStatusHistory { ClaimId = claims[0].Id, FromStatus = ClaimStatus.Submitted, ToStatus = ClaimStatus.Approved, ChangedByUserId = managerId, Reason = "Verified workshop invoice and depreciation deduction.", ChangedAt = now.AddDays(-45) },
            new ClaimStatusHistory { ClaimId = claims[0].Id, FromStatus = ClaimStatus.Approved, ToStatus = ClaimStatus.Closed, ChangedByUserId = claimsId, Reason = "NEFT settlement settled.", ChangedAt = now.AddDays(-44) },
            new ClaimStatusHistory { ClaimId = claims[1].Id, FromStatus = ClaimStatus.ApprovalPending, ToStatus = ClaimStatus.Approved, ChangedByUserId = financeId, Reason = "Approved itemized hospital summary within sub-limits.", ChangedAt = now.AddDays(-30) },
            new ClaimStatusHistory { ClaimId = claims[2].Id, FromStatus = ClaimStatus.ApprovalPending, ToStatus = ClaimStatus.Rejected, ChangedByUserId = managerId, Reason = "Optional reschedule excluded under policy terms.", ChangedAt = now.AddDays(-18) },
            new ClaimStatusHistory { ClaimId = claims[3].Id, FromStatus = ClaimStatus.VerificationPending, ToStatus = ClaimStatus.ApprovalPending, ChangedByUserId = claimsId, Reason = "Surveyor & estimate checklist complete.", ChangedAt = now.AddDays(-2) }
        );

        // 4. Approval decisions
        dbContext.ClaimApprovals.AddRange(
            new ClaimApproval { ClaimId = claims[0].Id, ReviewerUserId = managerId, Decision = ApprovalDecision.Approved, DecisionAmount = 48900.00m, MandatoryReason = "Workshop invoice verified; plastic parts depreciation applied.", DecidedAt = now.AddDays(-45) },
            new ClaimApproval { ClaimId = claims[1].Id, ReviewerUserId = financeId, Decision = ApprovalDecision.Approved, DecisionAmount = 136500.00m, MandatoryReason = "Admissible room rent and surgical package verified.", DecidedAt = now.AddDays(-30) },
            new ClaimApproval { ClaimId = claims[2].Id, ReviewerUserId = managerId, Decision = ApprovalDecision.Rejected, DecisionAmount = null, MandatoryReason = "Voluntary itinerary change without covered medical/carrier cancellation notice.", DecidedAt = now.AddDays(-18) }
        );

        // 5. Verification documents + real sample PDF bytes stored via IDocumentStorageService
        var samplePdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\n%ClaimBridge Fictional Verification Sample\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF");
        var sampleChecksum = Convert.ToHexString(SHA256.HashData(samplePdfBytes)).ToLowerInvariant();

        var docDefinitions = new[]
        {
            (Claim: claims[0], Customer: customers[0], Category: DocumentCategory.RepairEstimate, FileName: "garage-repair-invoice-1001.pdf", Key: "demo/2026/clm-0001-estimate.pdf", Status: DocumentStatus.Verified, Comments: "Verified workshop GSTIN and itemized labor/parts."),
            (Claim: claims[3], Customer: customers[2], Category: DocumentCategory.RepairEstimate, FileName: "property-cabinet-estimate-1004.pdf", Key: "demo/2026/clm-0004-estimate.pdf", Status: DocumentStatus.Verified, Comments: "Matches independent surveyor measurement report."),
            (Claim: claims[4], Customer: customers[4], Category: DocumentCategory.ClaimForm, FileName: "windshield-claim-form-1005.pdf", Key: "demo/2026/clm-0005-claimform.pdf", Status: DocumentStatus.UnderVerification, Comments: "Awaiting final workshop seal comparison."),
            (Claim: claims[6], Customer: customers[1], Category: DocumentCategory.MedicalBill, FileName: "physiotherapy-summary-scan.pdf", Key: "demo/2026/clm-0007-medbill.pdf", Status: DocumentStatus.ReplacementRequired, Comments: "Top margin cropped; request clear full-page PDF.")
        };

        var docs = new List<ClaimDocument>();
        foreach (var def in docDefinitions)
        {
            if (storageService is not null)
            {
                try
                {
                    await using var ms = new MemoryStream(samplePdfBytes);
                    await storageService.SaveAsync(def.Key, ms, "application/pdf", ct);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Could not seed object storage sample blob for {StorageKey}; continuing metadata seed.", def.Key);
                }
            }

            docs.Add(new ClaimDocument
            {
                ClaimId = def.Claim.Id,
                CustomerId = def.Customer.Id,
                Category = def.Category,
                OriginalFileName = def.FileName,
                StorageKey = def.Key,
                ContentType = "application/pdf",
                FileSizeBytes = samplePdfBytes.Length,
                Sha256Checksum = sampleChecksum,
                Status = def.Status,
                AssignedVerifierUserId = docsId,
                UploadedByUserId = docsId,
                ReviewerComments = def.Comments,
                RejectionReason = def.Status == DocumentStatus.ReplacementRequired ? "Scan border cut off hospital registration stamp." : null,
                Version = 1,
                UploadedAt = now.AddDays(-3),
                VerifiedAt = def.Status == DocumentStatus.Verified ? now.AddDays(-2) : null
            });
        }

        dbContext.ClaimDocuments.AddRange(docs);
        await dbContext.SaveChangesAsync(ct);

        dbContext.DocumentChecklistItems.AddRange(
            new DocumentChecklistItem { DocumentId = docs[0].Id, CheckName = "Valid GST workshop registration & date match", IsPassed = true, Notes = "Matched policy coverage period", CheckedByUserId = docsId, CheckedAt = now.AddDays(-2) },
            new DocumentChecklistItem { DocumentId = docs[1].Id, CheckName = "Estimate aligns with surveyor inspection report", IsPassed = true, Notes = "Within 2% tolerance", CheckedByUserId = docsId, CheckedAt = now.AddDays(-2) }
        );

        dbContext.DocumentAccessLogs.AddRange(
            new DocumentAccessLog { DocumentId = docs[0].Id, AccessedByUserId = docsId, AccessType = DocumentAccessType.Upload, IpAddress = "127.0.0.1", AccessedAt = now.AddDays(-3) },
            new DocumentAccessLog { DocumentId = docs[1].Id, AccessedByUserId = managerId, AccessType = DocumentAccessType.View, IpAddress = "127.0.0.1", AccessedAt = now.AddDays(-1) }
        );

        // 6. Operational cases (including 1 overdue & escalated case)
        var cases = new List<OperationalCase>
        {
            new()
            {
                CaseNumber = "CASE-2026-0001",
                ClaimId = claims[3].Id,
                CustomerId = customers[2].Id,
                Title = "Property Loss Surveyor Addendum Follow-Up",
                Description = "Coordinate final electrical inspection sign-off before manager payout.",
                Category = "Surveyor Coordination",
                Priority = CasePriority.Critical,
                Status = CaseStatus.Escalated,
                AssignedToUserId = backOfficeId,
                EscalatedToUserId = managerId,
                CreatedByUserId = backOfficeId,
                DueDate = now.AddDays(-1),
                CreatedAt = now.AddDays(-4),
                UpdatedAt = now.AddDays(-1)
            },
            new()
            {
                CaseNumber = "CASE-2026-0002",
                ClaimId = claims[4].Id,
                CustomerId = customers[4].Id,
                Title = "Confirm OEM Glass Availability & Workshop Bank NEFT",
                Description = "Verify cashless workshop account validation.",
                Category = "Vendor Settlement",
                Priority = CasePriority.Medium,
                Status = CaseStatus.InProgress,
                AssignedToUserId = backOfficeId,
                CreatedByUserId = claimsId,
                DueDate = now.AddDays(3),
                CreatedAt = now.AddDays(-2),
                UpdatedAt = now.AddDays(-1)
            },
            new()
            {
                CaseNumber = "CASE-2026-0003",
                ClaimId = claims[0].Id,
                CustomerId = customers[0].Id,
                Title = "Archive Cashless Settlement Voucher",
                Description = "Post-settlement reconciliation check.",
                Category = "Finance Reconciliation",
                Priority = CasePriority.Low,
                Status = CaseStatus.Resolved,
                AssignedToUserId = backOfficeId,
                CreatedByUserId = backOfficeId,
                DueDate = now.AddDays(-35),
                CreatedAt = now.AddDays(-42),
                UpdatedAt = now.AddDays(-40)
            }
        };

        dbContext.OperationalCases.AddRange(cases);
        await dbContext.SaveChangesAsync(ct);

        dbContext.CaseComments.Add(new CaseComment
        {
            CaseId = cases[0].Id,
            AuthorUserId = backOfficeId,
            IsInternal = true,
            CommentText = "[ESCALATED] SLA window exceeded while awaiting regional surveyor addendum; routed to Operations Manager.",
            CreatedAt = now.AddDays(-1)
        });

        // 7. Customer Support Tickets
        var tickets = new List<SupportTicket>
        {
            new()
            {
                TicketNumber = "TKT-2026-0001",
                CustomerId = customers[1].Id,
                ClaimId = claims[6].Id,
                Category = TicketCategory.DocumentHelp,
                Priority = TicketPriority.High,
                Status = TicketStatus.WaitingOnCustomer,
                AssignedToUserId = supportId,
                CreatedByUserId = supportId,
                Subject = "Guidance needed to re-upload full physiotherapy discharge PDF",
                Description = "Customer requested exact format requirements after ReplacementRequired status.",
                CreatedAt = now.AddDays(-2),
                UpdatedAt = now.AddDays(-1)
            },
            new()
            {
                TicketNumber = "TKT-2026-0002",
                CustomerId = customers[2].Id,
                ClaimId = claims[3].Id,
                Category = TicketCategory.ClaimInquiry,
                Priority = TicketPriority.Medium,
                Status = TicketStatus.InProgress,
                AssignedToUserId = supportId,
                CreatedByUserId = supportId,
                Subject = "Timeline inquiry on property claim payout approval",
                Description = "Policyholder asked when approval decision will finalize.",
                CreatedAt = now.AddDays(-1),
                UpdatedAt = now.AddHours(-6)
            },
            new()
            {
                TicketNumber = "TKT-2026-0003",
                CustomerId = customers[0].Id,
                ClaimId = claims[0].Id,
                Category = TicketCategory.Billing,
                Priority = TicketPriority.Low,
                Status = TicketStatus.Resolved,
                AssignedToUserId = supportId,
                CreatedByUserId = supportId,
                Subject = "Confirm NEFT UTR number for settled motor claim",
                Description = "Shared breakdown of sanctioned amount vs deductible.",
                ResolutionNotes = "Provided UTR reference and itemized settlement note to policyholder.",
                CreatedAt = now.AddDays(-43),
                UpdatedAt = now.AddDays(-42),
                ResolvedAt = now.AddDays(-42)
            }
        };

        dbContext.SupportTickets.AddRange(tickets);
        await dbContext.SaveChangesAsync(ct);

        dbContext.TicketMessages.AddRange(
            new TicketMessage { TicketId = tickets[0].Id, AuthorUserId = supportId, SenderType = TicketSenderType.Employee, IsInternal = false, MessageBody = "Please upload an uncropped PDF showing the hospital registration stamp at the top header.", CreatedAt = now.AddDays(-1) },
            new TicketMessage { TicketId = tickets[1].Id, AuthorUserId = null, SenderType = TicketSenderType.CustomerSimulated, IsInternal = false, MessageBody = "Thank you, could you confirm whether surveyor photos were received?", CreatedAt = now.AddHours(-12) },
            new TicketMessage { TicketId = tickets[1].Id, AuthorUserId = supportId, SenderType = TicketSenderType.Employee, IsInternal = true, MessageBody = "Confirmed receipt with Back Office team; routed to Operations Manager for final review.", CreatedAt = now.AddHours(-6) }
        );

        // 8. Operational Audit Logs
        dbContext.AuditLogs.AddRange(
            new AuditLog { UserId = managerId, UserEmail = "manager@abcassurance.local", Action = "ClaimApprovalDecided", EntityType = "Claim", EntityId = claims[0].Id.ToString(), NewValuesJson = "{\"Decision\":\"Approved\",\"Amount\":48900.00}", IpAddress = "127.0.0.1", OccurredAt = now.AddDays(-45) },
            new AuditLog { UserId = financeId, UserEmail = "finance@abcassurance.local", Action = "ClaimApprovalDecided", EntityType = "Claim", EntityId = claims[1].Id.ToString(), NewValuesJson = "{\"Decision\":\"Approved\",\"Amount\":136500.00}", IpAddress = "127.0.0.1", OccurredAt = now.AddDays(-30) },
            new AuditLog { UserId = managerId, UserEmail = "manager@abcassurance.local", Action = "ClaimApprovalDecided", EntityType = "Claim", EntityId = claims[2].Id.ToString(), NewValuesJson = "{\"Decision\":\"Rejected\"}", IpAddress = "127.0.0.1", OccurredAt = now.AddDays(-18) },
            new AuditLog { UserId = docsId, UserEmail = "docs@abcassurance.local", Action = "DocumentVerified", EntityType = "ClaimDocument", EntityId = docs[1].Id.ToString(), NewValuesJson = "{\"Status\":\"Verified\"}", IpAddress = "127.0.0.1", OccurredAt = now.AddDays(-2) },
            new AuditLog { UserId = backOfficeId, UserEmail = "backoffice@abcassurance.local", Action = "CaseEscalated", EntityType = "OperationalCase", EntityId = cases[0].Id.ToString(), NewValuesJson = "{\"EscalatedTo\":\"manager@abcassurance.local\"}", IpAddress = "127.0.0.1", OccurredAt = now.AddDays(-1) }
        );

        await dbContext.SaveChangesAsync(ct);
        logger.LogInformation("Seeded fictional ABC Assurance Services operational demonstration dataset.");
    }
}
