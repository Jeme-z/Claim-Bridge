import type { CustomerClaimSummary } from "@/features/customers/customerTypes";

export type PolicyCategory = "Motor" | "Health" | "Property" | "Travel";
export type PolicyStatus = "Active" | "Expired" | "Cancelled" | "Lapsed";

export interface PolicyListItem {
  id: number;
  policyNumber: string;
  customerId: number;
  customerCode: string;
  customerName: string;
  category: PolicyCategory;
  planName: string;
  coverageAmount: number;
  premiumAmount: number;
  startDate: string;
  expiryDate: string;
  status: PolicyStatus;
  claimCount: number;
}

export interface PolicyDetail {
  id: number;
  policyNumber: string;
  customerId: number;
  customerCode: string;
  customerName: string;
  customerEmail: string;
  category: PolicyCategory;
  planName: string;
  coverageAmount: number;
  premiumAmount: number;
  startDate: string;
  expiryDate: string;
  status: PolicyStatus;
  rowVersion: string;
  createdAt: string;
  updatedAt: string;
  claims: CustomerClaimSummary[];
}
