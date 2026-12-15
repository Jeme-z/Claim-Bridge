import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, ArrowLeft, MessageSquare, ShieldAlert } from "lucide-react";
import React, { useState } from "react";
import { Link, useParams } from "react-router-dom";
import { ErrorBanner, LoadingState } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input, Label } from "@/components/ui/input";
import { useAuth } from "@/features/auth/AuthContext";
import type { AssigneeOption } from "@/features/claims/claimTypes";
import { apiRequest } from "@/lib/api";
import { formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type { CaseDetail, CaseStatus } from "./caseTypes";

export function CaseDetailPage() {
  const { id } = useParams<{ id: string }>();
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();

  const canWrite = hasPermission(Permissions.CasesWrite);
  const canEscalate = hasPermission(Permissions.CasesEscalate);

  const [assigneeId, setAssigneeId] = useState("");
  const [selectedStatus, setSelectedStatus] = useState<CaseStatus | "">("");
  const [statusComment, setStatusComment] = useState("");
  const [escalateToId, setEscalateToId] = useState("");
  const [escalateReason, setEscalateReason] = useState("");
  const [commentText, setCommentText] = useState("");
  const [isInternalNote, setIsInternalNote] = useState(true);
  const [actionError, setActionError] = useState<string | null>(null);

  const caseQuery = useQuery({
    queryKey: ["case", id],
    queryFn: () => apiRequest<CaseDetail>(`/api/cases/${id}`),
    enabled: Boolean(id),
  });

  const assigneesQuery = useQuery({
    queryKey: ["cases-assignees"],
    queryFn: () => apiRequest<AssigneeOption[]>("/api/cases/assignees"),
    enabled: canWrite,
  });

  const refreshCase = async (updated: CaseDetail) => {
    queryClient.setQueryData(["case", id], updated);
    await queryClient.invalidateQueries({ queryKey: ["cases"] });
    await queryClient.invalidateQueries({ queryKey: ["cases-workload"] });
    setActionError(null);
  };

  const assignMutation = useMutation({
    mutationFn: (payload: { assignedToUserId: number | null; rowVersion: string }) =>
      apiRequest<CaseDetail>(`/api/cases/${id}/assign`, {
        method: "PATCH",
        body: JSON.stringify(payload),
      }),
    onSuccess: refreshCase,
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to reassign case."),
  });

  const statusMutation = useMutation({
    mutationFn: (payload: { status: CaseStatus; comment?: string; rowVersion: string }) =>
      apiRequest<CaseDetail>(`/api/cases/${id}/status`, {
        method: "PATCH",
        body: JSON.stringify(payload),
      }),
    onSuccess: async (updated) => {
      setStatusComment("");
      await refreshCase(updated);
    },
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to update status."),
  });

  const escalateMutation = useMutation({
    mutationFn: (payload: { escalatedToUserId: number; reason: string; rowVersion: string }) =>
      apiRequest<CaseDetail>(`/api/cases/${id}/escalate`, {
        method: "POST",
        body: JSON.stringify(payload),
      }),
    onSuccess: async (updated) => {
      setEscalateReason("");
      await refreshCase(updated);
    },
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to escalate case."),
  });

  const commentMutation = useMutation({
    mutationFn: (payload: { commentText: string; isInternal: boolean }) =>
      apiRequest<CaseDetail>(`/api/cases/${id}/comments`, {
        method: "POST",
        body: JSON.stringify(payload),
      }),
    onSuccess: async (updated) => {
      setCommentText("");
      await refreshCase(updated);
    },
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to add comment."),
  });

  if (caseQuery.isLoading) {
    return <LoadingState message="Loading operational case..." />;
  }

  if (caseQuery.isError || !caseQuery.data) {
    return (
      <ErrorBanner
        message={caseQuery.error instanceof Error ? caseQuery.error.message : "Case not found."}
      />
    );
  }

  const opCase = caseQuery.data;
  const effectiveAssignee =
    assigneeId !== "" ? assigneeId : opCase.assignedToUserId ? String(opCase.assignedToUserId) : "";
  const effectiveStatus = selectedStatus || (opCase.status === "Escalated" ? "InProgress" : opCase.status);

  const handleCommentSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!commentText.trim()) return;
    commentMutation.mutate({ commentText: commentText.trim(), isInternal: isInternalNote });
  };

  return (
    <div className="space-y-6">
      <div className="flex items-center gap-2 text-xs text-slate-600">
        <Link to="/cases" className="inline-flex items-center gap-1 hover:text-slate-900">
          <ArrowLeft className="h-3.5 w-3.5" />
          Back to Cases
        </Link>
      </div>

      <PageHeader
        title={`${opCase.caseNumber} — ${opCase.title}`}
        description={`${opCase.category} • Created ${formatDate(opCase.createdAt)}${
          opCase.claimNumber ? ` • Claim ${opCase.claimNumber}` : ""
        }`}
        badgeText={opCase.status}
      />

      {actionError && <ErrorBanner message={actionError} />}

      {opCase.isOverdue && (
        <div className="flex items-center gap-2 rounded-md border border-rose-200 bg-rose-50 px-4 py-2.5 text-xs font-medium text-rose-900">
          <AlertTriangle className="h-4 w-4 text-rose-600" />
          SLA Due Date ({formatDate(opCase.dueDate)}) has passed while case remains active.
        </div>
      )}

      <div className="grid gap-6 lg:grid-cols-3">
        <div className="space-y-6 lg:col-span-2">
          <Card>
            <CardHeader>
              <CardTitle>Case Details</CardTitle>
            </CardHeader>
            <CardContent className="space-y-3 text-sm">
              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <p className="text-xs text-slate-500">Priority &amp; Due Date</p>
                  <div className="mt-1 flex items-center gap-2">
                    <StatusBadge status={opCase.priority} />
                    <span className="text-xs text-slate-700">Due: {formatDate(opCase.dueDate)}</span>
                  </div>
                </div>
                <div>
                  <p className="text-xs text-slate-500">Assigned / Escalated</p>
                  <p className="text-xs text-slate-800">
                    Handler: <strong>{opCase.assignedToName ?? "Unassigned"}</strong>
                    {opCase.escalatedToName && ` • Escalated to: ${opCase.escalatedToName}`}
                  </p>
                </div>
              </div>
              {opCase.description && (
                <div className="border-t border-slate-100 pt-3">
                  <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                    Description
                  </p>
                  <p className="mt-1 whitespace-pre-wrap text-slate-800">{opCase.description}</p>
                </div>
              )}
            </CardContent>
          </Card>

          {/* Comments & Internal Notes */}
          <Card>
            <CardHeader>
              <CardTitle className="flex items-center gap-2">
                <MessageSquare className="h-4 w-4 text-slate-500" />
                Internal Notes &amp; Updates ({opCase.comments.length})
              </CardTitle>
            </CardHeader>
            <CardContent className="space-y-4">
              {canWrite && (
                <form onSubmit={handleCommentSubmit} className="space-y-2 border-b border-slate-100 pb-4">
                  <textarea
                    rows={2}
                    placeholder="Add internal operational note or update..."
                    className="w-full rounded-md border border-slate-300 px-3 py-2 text-sm"
                    value={commentText}
                    onChange={(e) => setCommentText(e.target.value)}
                  />
                  <div className="flex items-center justify-between">
                    <label className="inline-flex items-center gap-2 text-xs text-slate-700">
                      <input
                        type="checkbox"
                        checked={isInternalNote}
                        onChange={(e) => setIsInternalNote(e.target.checked)}
                      />
                      Internal team note only
                    </label>
                    <Button type="submit" size="sm" disabled={commentMutation.isPending}>
                      Post Note
                    </Button>
                  </div>
                </form>
              )}

              <div className="space-y-2.5">
                {opCase.comments.length === 0 ? (
                  <p className="text-xs text-slate-500">No notes recorded yet.</p>
                ) : (
                  opCase.comments.map((cm) => (
                    <div
                      key={cm.id}
                      className="rounded border border-slate-100 bg-slate-50 px-3 py-2.5 text-xs"
                    >
                      <div className="flex items-center justify-between">
                        <div className="flex items-center gap-2">
                          <span className="font-semibold text-slate-900">{cm.authorName}</span>
                          <Badge variant={cm.isInternal ? "warning" : "info"}>
                            {cm.isInternal ? "Internal" : "Update"}
                          </Badge>
                        </div>
                        <span className="text-slate-500 tabular-nums">
                          {new Date(cm.createdAt).toLocaleString()}
                        </span>
                      </div>
                      <p className="mt-1.5 text-slate-700">{cm.commentText}</p>
                    </div>
                  ))
                )}
              </div>
            </CardContent>
          </Card>
        </div>

        {/* Side Action Panels */}
        <div className="space-y-4">
          {canWrite && (
            <>
              <Card>
                <CardHeader>
                  <CardTitle>Assign / Reassign Case</CardTitle>
                </CardHeader>
                <CardContent className="space-y-2">
                  <select
                    aria-label="Reassign case handler"
                    className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                    value={effectiveAssignee}
                    onChange={(e) => setAssigneeId(e.target.value)}
                  >
                    <option value="">Unassigned</option>
                    {(assigneesQuery.data ?? []).map((emp) => (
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
                        assignedToUserId: effectiveAssignee ? Number(effectiveAssignee) : null,
                        rowVersion: opCase.rowVersion,
                      })
                    }
                  >
                    Save Assignment
                  </Button>
                </CardContent>
              </Card>

              <Card>
                <CardHeader>
                  <CardTitle>Update Case Status</CardTitle>
                </CardHeader>
                <CardContent className="space-y-2.5">
                  <select
                    aria-label="Select case status"
                    className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                    value={effectiveStatus}
                    onChange={(e) => setSelectedStatus(e.target.value as CaseStatus)}
                  >
                    <option value="Open">Open</option>
                    <option value="InProgress">In Progress</option>
                    <option value="OnHold">On Hold</option>
                    <option value="Resolved">Resolved</option>
                    <option value="Closed">Closed</option>
                  </select>
                  <Input
                    placeholder="Optional status note..."
                    value={statusComment}
                    onChange={(e) => setStatusComment(e.target.value)}
                  />
                  <Button
                    size="sm"
                    className="w-full"
                    disabled={statusMutation.isPending}
                    onClick={() =>
                      statusMutation.mutate({
                        status: effectiveStatus,
                        comment: statusComment.trim() || undefined,
                        rowVersion: opCase.rowVersion,
                      })
                    }
                  >
                    Update Status
                  </Button>
                </CardContent>
              </Card>
            </>
          )}

          {canEscalate && opCase.status !== "Closed" && (
            <Card className="border-rose-200">
              <CardHeader>
                <CardTitle className="flex items-center gap-2 text-rose-900">
                  <ShieldAlert className="h-4 w-4 text-rose-600" />
                  Escalate Case
                </CardTitle>
              </CardHeader>
              <CardContent className="space-y-2.5">
                <div className="space-y-1">
                  <Label htmlFor="esc-target">Escalate To</Label>
                  <select
                    id="esc-target"
                    className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                    value={escalateToId}
                    onChange={(e) => setEscalateToId(e.target.value)}
                  >
                    <option value="">Select manager/reviewer...</option>
                    {(assigneesQuery.data ?? []).map((emp) => (
                      <option key={emp.id} value={emp.id}>
                        {emp.fullName} ({emp.jobTitle})
                      </option>
                    ))}
                  </select>
                </div>
                <div className="space-y-1">
                  <Label htmlFor="esc-reason">Escalation Reason</Label>
                  <Input
                    id="esc-reason"
                    placeholder="SLA breach or disputed documentation"
                    value={escalateReason}
                    onChange={(e) => setEscalateReason(e.target.value)}
                  />
                </div>
                <Button
                  size="sm"
                  variant="danger"
                  className="w-full"
                  disabled={escalateMutation.isPending || !escalateToId || !escalateReason.trim()}
                  onClick={() =>
                    escalateMutation.mutate({
                      escalatedToUserId: Number(escalateToId),
                      reason: escalateReason.trim(),
                      rowVersion: opCase.rowVersion,
                    })
                  }
                >
                  Escalate Now
                </Button>
              </CardContent>
            </Card>
          )}
        </div>
      </div>
    </div>
  );
}
