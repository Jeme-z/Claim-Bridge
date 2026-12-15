export type CasePriority = "Low" | "Medium" | "High" | "Critical";
export type CaseStatus = "Open" | "InProgress" | "Escalated" | "OnHold" | "Resolved" | "Closed";

export interface CaseListItem {
  id: number;
  caseNumber: string;
  claimId: number | null;
  claimNumber: string | null;
  customerId: number | null;
  customerCode: string | null;
  customerName: string | null;
  title: string;
  category: string;
  priority: CasePriority;
  status: CaseStatus;
  assignedToUserId: number | null;
  assignedToName: string | null;
  escalatedToUserId: number | null;
  escalatedToName: string | null;
  dueDate: string | null;
  isOverdue: boolean;
  createdAt: string;
}

export interface CaseComment {
  id: number;
  authorUserId: number;
  authorName: string;
  isInternal: boolean;
  commentText: string;
  createdAt: string;
}

export interface CaseDetail {
  id: number;
  caseNumber: string;
  claimId: number | null;
  claimNumber: string | null;
  customerId: number | null;
  customerCode: string | null;
  customerName: string | null;
  title: string;
  description: string | null;
  category: string;
  priority: CasePriority;
  status: CaseStatus;
  assignedToUserId: number | null;
  assignedToName: string | null;
  escalatedToUserId: number | null;
  escalatedToName: string | null;
  dueDate: string | null;
  isOverdue: boolean;
  rowVersion: string;
  createdAt: string;
  updatedAt: string;
  comments: CaseComment[];
}

export interface EmployeeWorkloadItem {
  userId: number;
  employeeCode: string;
  fullName: string;
  jobTitle: string;
  openCases: number;
  escalatedCases: number;
  overdueCases: number;
  activeClaims: number;
}
