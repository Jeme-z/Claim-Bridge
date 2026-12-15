import type { PolicyCategory } from "@/features/policies/policyTypes";

export type ClaimPriority = "Low" | "Medium" | "High" | "Critical";

export type ClaimStatus =
  | "Draft"
  | "Submitted"
  | "AwaitingDocuments"
  | "UnderReview"
  | "VerificationPending"
  | "ApprovalPending"
  | "Approved"
  | "Rejected"
  | "Closed";

export interface ClaimListItem {
  id: number;
  claimNumber: string;
  customerId: number;
  customerCode: string;
  customerName: string;
  policyId: number;
  policyNumber: string;
  policyCategory: PolicyCategory;
  title: string;
  claimedAmount: number;
  approvedAmount: number | null;
  priority: ClaimPriority;
  status: ClaimStatus;
  assignedToUserId: number | null;
  assignedToName: string | null;
  incidentDate: string;
  submittedAt: string | null;
  createdAt: string;
}

export interface ClaimStatusHistoryItem {
  id: number;
  fromStatus: ClaimStatus;
  toStatus: ClaimStatus;
  changedByUserId: number;
  changedByName: string;
  reason: string | null;
  changedAt: string;
}

export interface ClaimDetail {
  id: number;
  claimNumber: string;
  customerId: number;
  customerCode: string;
  customerName: string;
  policyId: number;
  policyNumber: string;
  policyCategory: PolicyCategory;
  policyPlanName: string;
  policyCoverageAmount: number;
  assignedToUserId: number | null;
  assignedToName: string | null;
  title: string;
  description: string;
  incidentDate: string;
  submittedAt: string | null;
  claimedAmount: number;
  approvedAmount: number | null;
  priority: ClaimPriority;
  status: ClaimStatus;
  allowedNextStatuses: ClaimStatus[];
  closedAt: string | null;
  rowVersion: string;
  createdAt: string;
  updatedAt: string;
  statusHistory: ClaimStatusHistoryItem[];
}

export interface AssigneeOption {
  id: number;
  employeeCode: string;
  fullName: string;
  jobTitle: string;
}
