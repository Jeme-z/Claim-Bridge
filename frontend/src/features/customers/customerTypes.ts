export type CustomerStatus = "Active" | "Inactive" | "Suspended";
export type KycStatus = "Pending" | "Verified" | "Rejected";

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface CustomerListItem {
  id: number;
  customerCode: string;
  fullName: string;
  email: string;
  phone: string;
  city: string | null;
  state: string | null;
  status: CustomerStatus;
  kycStatus: KycStatus;
  policyCount: number;
  claimCount: number;
  createdAt: string;
}

export interface CustomerPolicySummary {
  id: number;
  policyNumber: string;
  category: "Motor" | "Health" | "Property" | "Travel";
  planName: string;
  coverageAmount: number;
  premiumAmount: number;
  startDate: string;
  expiryDate: string;
  status: "Active" | "Expired" | "Cancelled" | "Lapsed";
}

export interface CustomerClaimSummary {
  id: number;
  claimNumber: string;
  policyNumber: string;
  title: string;
  claimedAmount: number;
  approvedAmount: number | null;
  priority: "Low" | "Medium" | "High" | "Critical";
  status: string;
  createdAt: string;
}

export interface CustomerDetail {
  id: number;
  customerCode: string;
  fullName: string;
  email: string;
  phone: string;
  addressLine: string | null;
  city: string | null;
  state: string | null;
  postalCode: string | null;
  status: CustomerStatus;
  kycStatus: KycStatus;
  createdAt: string;
  updatedAt: string;
  policies: CustomerPolicySummary[];
  claims: CustomerClaimSummary[];
}
