import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { FileUp, Search, X } from "lucide-react";
import React, { useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { DataTable, type DataColumn } from "@/components/shared/DataTable";
import { ErrorBanner } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input, Label } from "@/components/ui/input";
import { useAuth } from "@/features/auth/AuthContext";
import type { ClaimListItem } from "@/features/claims/claimTypes";
import type { CustomerListItem, PagedResult } from "@/features/customers/customerTypes";
import { apiRequest } from "@/lib/api";
import { formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type { DocumentCategory, DocumentDetail, DocumentListItem, DocumentStatus } from "./documentTypes";

function formatFileSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

export function DocumentsPage() {
  const { user, hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const [searchParams] = useSearchParams();
  const canUpload = hasPermission(Permissions.DocumentsUpload);

  const initialClaimId = searchParams.get("claimId") ?? "";
  const initialCustomerId = searchParams.get("customerId") ?? "";
  const initialReplaceId = searchParams.get("replaceDocId") ?? "";

  const [search, setSearch] = useState("");
  const [categoryFilter, setCategoryFilter] = useState<DocumentCategory | "">("");
  const [statusFilter, setStatusFilter] = useState<DocumentStatus | "">("");
  const [assignedToMe, setAssignedToMe] = useState(false);
  const [page, setPage] = useState(1);

  const [showUpload, setShowUpload] = useState(Boolean(initialReplaceId || initialClaimId));
  const [uploadCustomerId, setUploadCustomerId] = useState(initialCustomerId);
  const [uploadClaimId, setUploadClaimId] = useState(initialClaimId);
  const [uploadCategory, setUploadCategory] = useState<DocumentCategory>("ClaimForm");
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [uploadError, setUploadError] = useState<string | null>(null);

  const queryParams = new URLSearchParams({
    page: String(page),
    pageSize: "10",
  });
  if (search.trim()) queryParams.set("search", search.trim());
  if (categoryFilter) queryParams.set("category", categoryFilter);
  if (statusFilter) queryParams.set("status", statusFilter);
  if (initialClaimId) queryParams.set("claimId", initialClaimId);
  if (assignedToMe && user) queryParams.set("assignedVerifierUserId", String(user.id));

  const documentsQuery = useQuery({
    queryKey: ["documents", search, categoryFilter, statusFilter, initialClaimId, assignedToMe, page],
    queryFn: () => apiRequest<PagedResult<DocumentListItem>>(`/api/documents?${queryParams}`),
  });

  const customersQuery = useQuery({
    queryKey: ["doc-form-customers"],
    queryFn: () => apiRequest<PagedResult<CustomerListItem>>("/api/customers?page=1&pageSize=100"),
    enabled: showUpload && canUpload,
  });

  const claimsQuery = useQuery({
    queryKey: ["doc-form-claims", uploadCustomerId],
    queryFn: () =>
      apiRequest<PagedResult<ClaimListItem>>(
        `/api/claims?customerId=${uploadCustomerId}&page=1&pageSize=100`
      ),
    enabled: showUpload && canUpload && Number(uploadCustomerId) > 0,
  });

  const uploadMutation = useMutation({
    mutationFn: async () => {
      if (!uploadCustomerId) throw new Error("Select a customer.");
      if (!selectedFile) throw new Error("Select a PDF or image file to upload.");

      const formData = new FormData();
      formData.append("customerId", uploadCustomerId);
      if (uploadClaimId) formData.append("claimId", uploadClaimId);
      formData.append("category", uploadCategory);
      if (initialReplaceId) formData.append("replacesDocumentId", initialReplaceId);
      formData.append("file", selectedFile);

      return apiRequest<DocumentDetail>("/api/documents/upload", {
        method: "POST",
        body: formData,
      });
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["documents"] });
      setSelectedFile(null);
      setUploadError(null);
      setShowUpload(false);
    },
    onError: (err) => {
      setUploadError(err instanceof Error ? err.message : "Upload failed.");
    },
  });

  const columns: DataColumn<DocumentListItem>[] = [
    {
      key: "fileName",
      header: "Document",
      render: (d) => (
        <div>
          <Link
            to={`/documents/${d.id}`}
            className="font-medium text-blue-700 hover:underline"
          >
            {d.originalFileName}
          </Link>
          <p className="text-xs text-slate-500">
            {d.category} • v{d.version} • {formatFileSize(d.fileSizeBytes)}
          </p>
        </div>
      ),
    },
    {
      key: "customer",
      header: "Customer & Claim",
      render: (d) => (
        <div className="text-xs">
          <p className="font-medium text-slate-800">{d.customerName}</p>
          <p className="font-mono text-slate-500">
            {d.claimNumber ? d.claimNumber : d.customerCode}
          </p>
        </div>
      ),
    },
    {
      key: "status",
      header: "Verification Status",
      render: (d) => <StatusBadge status={d.status} />,
    },
    {
      key: "verifier",
      header: "Assigned Verifier",
      render: (d) => (
        <span className="text-xs text-slate-700">{d.assignedVerifierName || "Unassigned"}</span>
      ),
    },
    {
      key: "uploadedAt",
      header: "Uploaded",
      render: (d) => <span className="text-xs text-slate-600">{formatDate(d.uploadedAt)}</span>,
    },
  ];

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    setUploadError(null);
    uploadMutation.mutate();
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title="Document Verification"
        description="Upload fictional claim/KYC evidence securely, execute review checklists, and verify authenticity."
        actions={
          canUpload && (
            <Button onClick={() => setShowUpload((prev) => !prev)}>
              {showUpload ? <X className="h-4 w-4" /> : <FileUp className="h-4 w-4" />}
              {showUpload ? "Close Upload" : "Upload Document"}
            </Button>
          )
        }
      />

      {showUpload && canUpload && (
        <Card>
          <CardHeader>
            <CardTitle>
              {initialReplaceId
                ? `Upload Replacement for Document #${initialReplaceId}`
                : "Upload Verification Document (PDF / PNG / JPG / WEBP, max 10 MB)"}
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            {uploadError && <ErrorBanner message={uploadError} />}
            <form onSubmit={handleSubmit} className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
              <div className="space-y-1">
                <Label htmlFor="doc-customer">Customer</Label>
                <select
                  id="doc-customer"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  value={uploadCustomerId}
                  onChange={(e) => {
                    setUploadCustomerId(e.target.value);
                    setUploadClaimId("");
                  }}
                >
                  <option value="">Select customer...</option>
                  {(customersQuery.data?.items ?? []).map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.customerCode} — {c.fullName}
                    </option>
                  ))}
                </select>
              </div>

              <div className="space-y-1">
                <Label htmlFor="doc-claim">Linked Claim (Optional)</Label>
                <select
                  id="doc-claim"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  disabled={!uploadCustomerId}
                  value={uploadClaimId}
                  onChange={(e) => setUploadClaimId(e.target.value)}
                >
                  <option value="">Customer KYC / General</option>
                  {(claimsQuery.data?.items ?? []).map((cl) => (
                    <option key={cl.id} value={cl.id}>
                      {cl.claimNumber} — {cl.title}
                    </option>
                  ))}
                </select>
              </div>

              <div className="space-y-1">
                <Label htmlFor="doc-category">Category</Label>
                <select
                  id="doc-category"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  value={uploadCategory}
                  onChange={(e) => setUploadCategory(e.target.value as DocumentCategory)}
                >
                  <option value="PolicyCopy">Policy Copy</option>
                  <option value="ClaimForm">Claim Form</option>
                  <option value="MedicalBill">Medical Bill</option>
                  <option value="PoliceReport">Police Report</option>
                  <option value="RepairEstimate">Repair Estimate</option>
                  <option value="KycProof">KYC Proof (Fictional)</option>
                  <option value="Other">Other</option>
                </select>
              </div>

              <div className="space-y-1">
                <Label htmlFor="doc-file">File</Label>
                <input
                  id="doc-file"
                  type="file"
                  accept=".pdf,.png,.jpg,.jpeg,.webp"
                  className="block w-full text-xs text-slate-600 file:mr-2 file:rounded file:border file:border-slate-300 file:bg-slate-50 file:px-2.5 file:py-1.5 file:text-xs file:font-medium"
                  onChange={(e) => setSelectedFile(e.target.files?.[0] ?? null)}
                />
              </div>

              <div className="flex items-center justify-between sm:col-span-2 lg:col-span-4">
                <p className="text-xs text-slate-500">
                  Uploaded documents enter status <strong>Received</strong> and require reviewer checklist verification.
                </p>
                <Button type="submit" disabled={uploadMutation.isPending}>
                  {uploadMutation.isPending ? "Uploading..." : "Upload Securely"}
                </Button>
              </div>
            </form>
          </CardContent>
        </Card>
      )}

      {/* Search & Filters */}
      <div className="flex flex-col gap-3 rounded-md border border-slate-200 bg-white p-3 sm:flex-row sm:items-center">
        <div className="relative flex-1">
          <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
          <Input
            aria-label="Search documents"
            placeholder="Search by file name, customer, or claim number..."
            className="pl-9"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
          />
        </div>
        <select
          aria-label="Filter by document category"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm text-slate-800"
          value={categoryFilter}
          onChange={(e) => {
            setCategoryFilter(e.target.value as DocumentCategory | "");
            setPage(1);
          }}
        >
          <option value="">All Categories</option>
          <option value="PolicyCopy">Policy Copy</option>
          <option value="ClaimForm">Claim Form</option>
          <option value="MedicalBill">Medical Bill</option>
          <option value="PoliceReport">Police Report</option>
          <option value="RepairEstimate">Repair Estimate</option>
          <option value="KycProof">KYC Proof</option>
          <option value="Other">Other</option>
        </select>
        <select
          aria-label="Filter by document status"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm text-slate-800"
          value={statusFilter}
          onChange={(e) => {
            setStatusFilter(e.target.value as DocumentStatus | "");
            setPage(1);
          }}
        >
          <option value="">All Statuses</option>
          <option value="Pending">Pending</option>
          <option value="Received">Received</option>
          <option value="UnderVerification">Under Verification</option>
          <option value="Verified">Verified</option>
          <option value="Rejected">Rejected</option>
          <option value="ReplacementRequired">Replacement Required</option>
        </select>
        <label className="inline-flex items-center gap-2 px-1 text-xs font-medium text-slate-700 whitespace-nowrap">
          <input
            type="checkbox"
            checked={assignedToMe}
            onChange={(e) => {
              setAssignedToMe(e.target.checked);
              setPage(1);
            }}
          />
          Assigned to me
        </label>
      </div>

      {documentsQuery.isError && (
        <ErrorBanner
          message={
            documentsQuery.error instanceof Error
              ? documentsQuery.error.message
              : "Failed to load documents."
          }
          onRetry={() => void documentsQuery.refetch()}
        />
      )}

      <DataTable
        columns={columns}
        data={documentsQuery.data?.items ?? []}
        rowKey={(d) => d.id}
        isLoading={documentsQuery.isLoading}
        emptyTitle="No documents found"
        emptyDescription="Upload a claim or KYC verification document to begin review."
        page={documentsQuery.data?.page}
        totalPages={documentsQuery.data?.totalPages}
        onPageChange={setPage}
      />
    </div>
  );
}
