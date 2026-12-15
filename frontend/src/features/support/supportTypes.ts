export type TicketCategory =
  | "ClaimInquiry"
  | "PolicyUpdate"
  | "DocumentHelp"
  | "Billing"
  | "Complaint"
  | "General";

export type TicketPriority = "Low" | "Medium" | "High" | "Urgent";

export type TicketStatus =
  | "New"
  | "Assigned"
  | "InProgress"
  | "WaitingOnCustomer"
  | "Resolved"
  | "Closed";

export type TicketSenderType = "Employee" | "CustomerSimulated";

export interface SupportTicketListItem {
  id: number;
  ticketNumber: string;
  customerId: number;
  customerCode: string;
  customerName: string;
  claimId: number | null;
  claimNumber: string | null;
  category: TicketCategory;
  priority: TicketPriority;
  status: TicketStatus;
  subject: string;
  assignedToUserId: number | null;
  assignedToName: string | null;
  createdAt: string;
  resolvedAt: string | null;
}

export interface TicketMessageItem {
  id: number;
  authorUserId: number | null;
  authorName: string;
  senderType: TicketSenderType;
  isInternal: boolean;
  messageBody: string;
  createdAt: string;
}

export interface SupportTicketDetail {
  id: number;
  ticketNumber: string;
  customerId: number;
  customerCode: string;
  customerName: string;
  customerEmail: string;
  claimId: number | null;
  claimNumber: string | null;
  category: TicketCategory;
  priority: TicketPriority;
  status: TicketStatus;
  assignedToUserId: number | null;
  assignedToName: string | null;
  subject: string;
  description: string;
  resolutionNotes: string | null;
  rowVersion: string;
  createdAt: string;
  updatedAt: string;
  resolvedAt: string | null;
  messages: TicketMessageItem[];
}
