import type { ClaimPriority } from "@/features/claims/claimTypes";
import type { PolicyCategory } from "@/features/policies/policyTypes";

export type ApprovalDecision = "Approved" | "Rejected" | "ReturnedForReview";

export interface PendingApprovalClaim {
  claimId: number;
  claimNumber: string;
  customerId: number;
  customerName: string;
  policyNumber: string;
  policyCategory: PolicyCategory;
  policyCoverageAmount: number;
  title: string;
  claimedAmount: number;
  priority: ClaimPriority;
  submittedAt: string | null;
  assignedReviewerUserId: number | null;
  assignedReviewerName: string | null;
  verifiedDocumentCount: number;
  totalDocumentCount: number;
  rowVersion: string;
}

export interface ApprovalHistoryItem {
  id: number;
  claimId: number;
  claimNumber: string;
  customerName: string;
  reviewerUserId: number;
  reviewerName: string;
  decision: ApprovalDecision;
  decisionAmount: number | null;
  mandatoryReason: string;
  decidedAt: string;
}
