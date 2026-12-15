export type DocumentCategory =
  | "PolicyCopy"
  | "ClaimForm"
  | "MedicalBill"
  | "PoliceReport"
  | "RepairEstimate"
  | "KycProof"
  | "Other";

export type DocumentStatus =
  | "Pending"
  | "Received"
  | "UnderVerification"
  | "Verified"
  | "Rejected"
  | "ReplacementRequired";

export interface DocumentListItem {
  id: number;
  claimId: number | null;
  claimNumber: string | null;
  customerId: number;
  customerCode: string;
  customerName: string;
  category: DocumentCategory;
  originalFileName: string;
  contentType: string;
  fileSizeBytes: number;
  status: DocumentStatus;
  version: number;
  assignedVerifierUserId: number | null;
  assignedVerifierName: string | null;
  uploadedAt: string;
  verifiedAt: string | null;
}

export interface DocumentChecklistItem {
  id: number;
  checkName: string;
  isPassed: boolean;
  notes: string | null;
  checkedByUserId: number;
  checkedByName: string;
  checkedAt: string;
}

export interface DocumentAccessHistoryItem {
  id: number;
  accessedByUserId: number;
  accessedByName: string;
  accessType: string;
  ipAddress: string | null;
  accessedAt: string;
}

export interface DocumentDetail {
  id: number;
  claimId: number | null;
  claimNumber: string | null;
  customerId: number;
  customerCode: string;
  customerName: string;
  category: DocumentCategory;
  originalFileName: string;
  contentType: string;
  fileSizeBytes: number;
  sha256Checksum: string;
  status: DocumentStatus;
  assignedVerifierUserId: number | null;
  assignedVerifierName: string | null;
  uploadedByUserId: number;
  uploadedByName: string;
  reviewerComments: string | null;
  rejectionReason: string | null;
  version: number;
  replacesDocumentId: number | null;
  rowVersion: string;
  uploadedAt: string;
  verifiedAt: string | null;
  checklistItems: DocumentChecklistItem[];
  accessHistory: DocumentAccessHistoryItem[];
}
