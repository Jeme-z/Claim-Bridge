import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, CheckCircle2, Download, FileCheck, ShieldAlert, XCircle } from "lucide-react";
import React, { useState } from "react";
import { Link, useParams } from "react-router-dom";
import { ErrorBanner, LoadingState } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input, Label } from "@/components/ui/input";
import { useAuth } from "@/features/auth/AuthContext";
import type { AssigneeOption } from "@/features/claims/claimTypes";
import { apiDownloadBlob, apiRequest } from "@/lib/api";
import { formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type { DocumentDetail, DocumentStatus } from "./documentTypes";

export function DocumentDetailPage() {
  const { id } = useParams<{ id: string }>();
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();

  const canVerify = hasPermission(Permissions.DocumentsVerify);
  const canUpload = hasPermission(Permissions.DocumentsUpload);

  const [checkName, setCheckName] = useState("");
  const [checkPassed, setCheckPassed] = useState(true);
  const [checkNotes, setCheckNotes] = useState("");
  const [reviewerComments, setReviewerComments] = useState("");
  const [rejectionReason, setRejectionReason] = useState("");
  const [selectedVerifierId, setSelectedVerifierId] = useState("");
  const [actionError, setActionError] = useState<string | null>(null);
  const [downloading, setDownloading] = useState(false);

  const docQuery = useQuery({
    queryKey: ["document", id],
    queryFn: () => apiRequest<DocumentDetail>(`/api/documents/${id}`),
    enabled: Boolean(id),
  });

  const verifiersQuery = useQuery({
    queryKey: ["document-verifiers"],
    queryFn: () => apiRequest<AssigneeOption[]>("/api/documents/verifiers"),
    enabled: canVerify,
  });

  const assignMutation = useMutation({
    mutationFn: (payload: { assignedVerifierUserId: number | null; rowVersion: string }) =>
      apiRequest<DocumentDetail>(`/api/documents/${id}/assign`, {
        method: "PATCH",
        body: JSON.stringify(payload),
      }),
    onSuccess: async (updated) => {
      queryClient.setQueryData(["document", id], updated);
      await queryClient.invalidateQueries({ queryKey: ["documents"] });
      setActionError(null);
    },
    onError: (err) => {
      setActionError(err instanceof Error ? err.message : "Failed to assign verifier.");
    },
  });

  const checklistMutation = useMutation({
    mutationFn: (payload: { checkName: string; isPassed: boolean; notes?: string }) =>
      apiRequest<DocumentDetail>(`/api/documents/${id}/checklist`, {
        method: "POST",
        body: JSON.stringify(payload),
      }),
    onSuccess: async (updated) => {
      queryClient.setQueryData(["document", id], updated);
      await queryClient.invalidateQueries({ queryKey: ["documents"] });
      setCheckName("");
      setCheckNotes("");
      setActionError(null);
    },
    onError: (err) => {
      setActionError(err instanceof Error ? err.message : "Failed to add checklist item.");
    },
  });

  const verifyMutation = useMutation({
    mutationFn: (payload: {
      targetStatus: DocumentStatus;
      reviewerComments?: string;
      rejectionReason?: string;
      rowVersion: string;
    }) =>
      apiRequest<DocumentDetail>(`/api/documents/${id}/verify`, {
        method: "PATCH",
        body: JSON.stringify(payload),
      }),
    onSuccess: async (updated) => {
      queryClient.setQueryData(["document", id], updated);
      await queryClient.invalidateQueries({ queryKey: ["documents"] });
      setActionError(null);
    },
    onError: (err) => {
      setActionError(err instanceof Error ? err.message : "Failed to update verification status.");
    },
  });

  const handleProtectedDownload = async () => {
    if (!docQuery.data) return;
    setDownloading(true);
    setActionError(null);
    try {
      const { blob } = await apiDownloadBlob(`/api/documents/${docQuery.data.id}/download`);
      const objectUrl = URL.createObjectURL(blob);
      const anchor = document.createElement("a");
      anchor.href = objectUrl;
      anchor.download = docQuery.data.originalFileName;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      URL.revokeObjectURL(objectUrl);
      await queryClient.invalidateQueries({ queryKey: ["document", id] });
    } catch (err) {
      setActionError(err instanceof Error ? err.message : "Unable to download protected file.");
    } finally {
      setDownloading(false);
    }
  };

  if (docQuery.isLoading) {
    return <LoadingState message="Loading document verification record..." />;
  }

  if (docQuery.isError || !docQuery.data) {
    return (
      <ErrorBanner
        message={docQuery.error instanceof Error ? docQuery.error.message : "Document not found."}
      />
    );
  }

  const doc = docQuery.data;
  const effectiveVerifier =
    selectedVerifierId !== ""
      ? selectedVerifierId
      : doc.assignedVerifierUserId
        ? String(doc.assignedVerifierUserId)
        : "";

  const handleChecklistSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!checkName.trim()) {
      setActionError("Checklist item name is required.");
      return;
    }
    checklistMutation.mutate({
      checkName: checkName.trim(),
      isPassed: checkPassed,
      notes: checkNotes.trim() || undefined,
    });
  };

  return (
    <div className="space-y-6">
      <div className="flex items-center gap-2 text-xs text-slate-600">
        <Link to="/documents" className="inline-flex items-center gap-1 hover:text-slate-900">
          <ArrowLeft className="h-3.5 w-3.5" />
          Back to Documents
        </Link>
      </div>

      <PageHeader
        title={`${doc.originalFileName} (v${doc.version})`}
        description={`${doc.category} • Customer: ${doc.customerName} (${doc.customerCode})${
          doc.claimNumber ? ` • Claim: ${doc.claimNumber}` : ""
        }`}
        badgeText={doc.status}
        actions={
          <Button variant="secondary" disabled={downloading} onClick={() => void handleProtectedDownload()}>
            <Download className="h-4 w-4" />
            {downloading ? "Downloading..." : "Download Protected File"}
          </Button>
        }
      />

      {actionError && <ErrorBanner message={actionError} />}

      {(doc.status === "Rejected" || doc.status === "ReplacementRequired") && canUpload && (
        <div className="flex items-center justify-between rounded-md border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-900">
          <div className="flex items-center gap-2">
            <ShieldAlert className="h-4 w-4 shrink-0 text-amber-700" />
            <span>
              <strong>Reason:</strong> {doc.rejectionReason || "Replacement requested."}
            </span>
          </div>
          <Link
            to={`/documents?replaceDocId=${doc.id}&customerId=${doc.customerId}${
              doc.claimId ? `&claimId=${doc.claimId}` : ""
            }`}
            className="text-xs font-semibold text-blue-700 hover:underline"
          >
            Upload Replacement Version →
          </Link>
        </div>
      )}

      <div className="grid gap-6 lg:grid-cols-3">
        {/* Metadata & Checklist */}
        <div className="space-y-6 lg:col-span-2">
          <Card>
            <CardHeader>
              <CardTitle>Integrity &amp; Storage Metadata</CardTitle>
            </CardHeader>
            <CardContent className="grid gap-3 text-xs sm:grid-cols-2">
              <div>
                <p className="text-slate-500">MIME Type &amp; Size</p>
                <p className="font-medium text-slate-900">
                  {doc.contentType} ({doc.fileSizeBytes.toLocaleString()} bytes)
                </p>
              </div>
              <div>
                <p className="text-slate-500">Uploaded By</p>
                <p className="font-medium text-slate-900">
                  {doc.uploadedByName} on {formatDate(doc.uploadedAt)}
                </p>
              </div>
              <div className="sm:col-span-2">
                <p className="text-slate-500">SHA-256 Checksum</p>
                <p className="font-mono text-[11px] break-all text-slate-800">{doc.sha256Checksum}</p>
              </div>
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle className="flex items-center gap-2">
                <FileCheck className="h-4 w-4 text-slate-500" />
                Document Review Checklist ({doc.checklistItems.length})
              </CardTitle>
            </CardHeader>
            <CardContent className="space-y-4">
              {doc.checklistItems.length === 0 ? (
                <p className="text-xs text-slate-500">
                  No checklist items recorded yet. Complete at least one passing check before marking as Verified.
                </p>
              ) : (
                <div className="space-y-2">
                  {doc.checklistItems.map((item) => (
                    <div
                      key={item.id}
                      className="flex items-start justify-between rounded border border-slate-100 bg-slate-50 px-3 py-2 text-xs"
                    >
                      <div className="flex items-start gap-2">
                        {item.isPassed ? (
                          <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-emerald-600" />
                        ) : (
                          <XCircle className="mt-0.5 h-4 w-4 shrink-0 text-rose-600" />
                        )}
                        <div>
                          <p className="font-semibold text-slate-900">{item.checkName}</p>
                          {item.notes && <p className="text-slate-600">{item.notes}</p>}
                        </div>
                      </div>
                      <span className="text-slate-500">{item.checkedByName}</span>
                    </div>
                  ))}
                </div>
              )}

              {canVerify && (
                <form onSubmit={handleChecklistSubmit} className="grid gap-3 border-t border-slate-100 pt-3 sm:grid-cols-3">
                  <Input
                    placeholder="Check (e.g. Signature legible)"
                    value={checkName}
                    onChange={(e) => setCheckName(e.target.value)}
                  />
                  <select
                    aria-label="Checklist outcome"
                    className="h-9 rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                    value={checkPassed ? "pass" : "fail"}
                    onChange={(e) => setCheckPassed(e.target.value === "pass")}
                  >
                    <option value="pass">Passed</option>
                    <option value="fail">Failed</option>
                  </select>
                  <Button type="submit" size="sm" disabled={checklistMutation.isPending}>
                    Add Check
                  </Button>
                  <div className="sm:col-span-3">
                    <Input
                      placeholder="Optional reviewer notes..."
                      value={checkNotes}
                      onChange={(e) => setCheckNotes(e.target.value)}
                    />
                  </div>
                </form>
              )}
            </CardContent>
          </Card>
        </div>

        {/* Reviewer Assignment & Verification Decision */}
        <div className="space-y-4">
          <Card>
            <CardHeader>
              <CardTitle>Verifier Assignment</CardTitle>
            </CardHeader>
            <CardContent className="space-y-2 text-xs">
              <p className="text-slate-600">
                Assigned:{" "}
                <strong className="text-slate-900">
                  {doc.assignedVerifierName ?? "Unassigned"}
                </strong>
              </p>
              {canVerify && (
                <>
                  <select
                    aria-label="Assign document verifier"
                    className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                    value={effectiveVerifier}
                    onChange={(e) => setSelectedVerifierId(e.target.value)}
                  >
                    <option value="">Unassigned</option>
                    {(verifiersQuery.data ?? []).map((emp) => (
                      <option key={emp.id} value={emp.id}>
                        {emp.fullName} ({emp.jobTitle})
                      </option>
                    ))}
                  </select>
                  <Button
                    variant="secondary"
                    size="sm"
                    className="w-full"
                    disabled={assignMutation.isPending}
                    onClick={() =>
                      assignMutation.mutate({
                        assignedVerifierUserId: effectiveVerifier ? Number(effectiveVerifier) : null,
                        rowVersion: doc.rowVersion,
                      })
                    }
                  >
                    Save Verifier
                  </Button>
                </>
              )}
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Verification Decision</CardTitle>
            </CardHeader>
            <CardContent className="space-y-3">
              <StatusBadge status={doc.status} />
              {canVerify && (
                <div className="space-y-2.5">
                  <div className="space-y-1">
                    <Label htmlFor="rev-comments">Reviewer Comments</Label>
                    <textarea
                      id="rev-comments"
                      rows={2}
                      className="w-full rounded-md border border-slate-300 px-2.5 py-1.5 text-xs"
                      value={reviewerComments}
                      onChange={(e) => setReviewerComments(e.target.value)}
                    />
                  </div>
                  <div className="space-y-1">
                    <Label htmlFor="rej-reason">Rejection / Replacement Reason</Label>
                    <Input
                      id="rej-reason"
                      placeholder="Required when rejecting or requesting replacement"
                      value={rejectionReason}
                      onChange={(e) => setRejectionReason(e.target.value)}
                    />
                  </div>
                  <div className="grid grid-cols-1 gap-2 pt-1">
                    <Button
                      size="sm"
                      disabled={verifyMutation.isPending}
                      onClick={() =>
                        verifyMutation.mutate({
                          targetStatus: "Verified",
                          reviewerComments: reviewerComments.trim() || undefined,
                          rowVersion: doc.rowVersion,
                        })
                      }
                    >
                      Mark Verified
                    </Button>
                    <Button
                      size="sm"
                      variant="secondary"
                      disabled={verifyMutation.isPending}
                      onClick={() =>
                        verifyMutation.mutate({
                          targetStatus: "ReplacementRequired",
                          reviewerComments: reviewerComments.trim() || undefined,
                          rejectionReason: rejectionReason.trim() || undefined,
                          rowVersion: doc.rowVersion,
                        })
                      }
                    >
                      Request Replacement
                    </Button>
                    <Button
                      size="sm"
                      variant="danger"
                      disabled={verifyMutation.isPending}
                      onClick={() =>
                        verifyMutation.mutate({
                          targetStatus: "Rejected",
                          reviewerComments: reviewerComments.trim() || undefined,
                          rejectionReason: rejectionReason.trim() || undefined,
                          rowVersion: doc.rowVersion,
                        })
                      }
                    >
                      Reject Document
                    </Button>
                  </div>
                </div>
              )}
            </CardContent>
          </Card>
        </div>
      </div>

      {/* Document Access History */}
      <Card>
        <CardHeader>
          <CardTitle>Document Access &amp; Verification Trail ({doc.accessHistory.length})</CardTitle>
        </CardHeader>
        <CardContent className="space-y-2">
          {doc.accessHistory.map((log) => (
            <div
              key={log.id}
              className="flex items-center justify-between rounded border border-slate-100 bg-slate-50 px-3 py-2 text-xs"
            >
              <div>
                <StatusBadge status={log.accessType} />{" "}
                <span className="ml-2 font-medium text-slate-800">{log.accessedByName}</span>
              </div>
              <span className="text-slate-500 tabular-nums">
                {new Date(log.accessedAt).toLocaleString()}
              </span>
            </div>
          ))}
        </CardContent>
      </Card>
    </div>
  );
}
