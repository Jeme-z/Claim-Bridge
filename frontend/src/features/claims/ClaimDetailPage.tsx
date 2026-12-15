import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, ArrowRight, History, UserCheck } from "lucide-react";
import { useState } from "react";
import { Link, useParams } from "react-router-dom";
import { ErrorBanner, LoadingState } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Label } from "@/components/ui/input";
import { useAuth } from "@/features/auth/AuthContext";
import { apiRequest } from "@/lib/api";
import { formatCurrency, formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type { AssigneeOption, ClaimDetail, ClaimStatus } from "./claimTypes";

export function ClaimDetailPage() {
  const { id } = useParams<{ id: string }>();
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();

  const canTransition = hasPermission(Permissions.ClaimsTransition);
  const canApprove = hasPermission(Permissions.ClaimsApprove);

  const [reason, setReason] = useState("");
  const [actionError, setActionError] = useState<string | null>(null);
  const [selectedAssigneeId, setSelectedAssigneeId] = useState<string>("");

  const claimQuery = useQuery({
    queryKey: ["claim", id],
    queryFn: () => apiRequest<ClaimDetail>(`/api/claims/${id}`),
    enabled: Boolean(id),
  });

  const assigneesQuery = useQuery({
    queryKey: ["claim-assignees"],
    queryFn: () => apiRequest<AssigneeOption[]>("/api/claims/assignees"),
    enabled: canTransition,
  });

  const transitionMutation = useMutation({
    mutationFn: (payload: { targetStatus: ClaimStatus; reason?: string; rowVersion: string }) =>
      apiRequest<ClaimDetail>(`/api/claims/${id}/transition`, {
        method: "POST",
        body: JSON.stringify(payload),
      }),
    onSuccess: async (updated) => {
      queryClient.setQueryData(["claim", id], updated);
      await queryClient.invalidateQueries({ queryKey: ["claims"] });
      setReason("");
      setActionError(null);
    },
    onError: (err) => {
      setActionError(err instanceof Error ? err.message : "Failed to update claim status.");
    },
  });

  const assignMutation = useMutation({
    mutationFn: (payload: { assignedToUserId: number | null; rowVersion: string }) =>
      apiRequest<ClaimDetail>(`/api/claims/${id}/assign`, {
        method: "PATCH",
        body: JSON.stringify(payload),
      }),
    onSuccess: async (updated) => {
      queryClient.setQueryData(["claim", id], updated);
      await queryClient.invalidateQueries({ queryKey: ["claims"] });
      setActionError(null);
    },
    onError: (err) => {
      setActionError(err instanceof Error ? err.message : "Failed to assign claim.");
    },
  });

  if (claimQuery.isLoading) {
    return <LoadingState message="Loading claim dossier..." />;
  }

  if (claimQuery.isError || !claimQuery.data) {
    return (
      <ErrorBanner
        message={
          claimQuery.error instanceof Error ? claimQuery.error.message : "Claim record not found."
        }
      />
    );
  }

  const claim = claimQuery.data;
  const visibleTransitions = claim.allowedNextStatuses.filter((next) => {
    if (next === "Approved" || next === "Rejected") {
      return canApprove;
    }
    return true;
  });

  const effectiveAssignee =
    selectedAssigneeId !== ""
      ? selectedAssigneeId
      : claim.assignedToUserId
        ? String(claim.assignedToUserId)
        : "";

  return (
    <div className="space-y-6">
      <div className="flex items-center gap-2 text-xs text-slate-600">
        <Link to="/claims" className="inline-flex items-center gap-1 hover:text-slate-900">
          <ArrowLeft className="h-3.5 w-3.5" />
          Back to Claims
        </Link>
      </div>

      <PageHeader
        title={`${claim.claimNumber} — ${claim.title}`}
        description={`Filed ${formatDate(claim.createdAt)} • Policy ${claim.policyNumber} (${claim.policyCategory})`}
        badgeText={claim.status}
        actions={
          <div className="flex items-center gap-2">
            <Link
              to={`/documents?claimId=${claim.id}&customerId=${claim.customerId}`}
              className="rounded-md border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50"
            >
              Claim Documents →
            </Link>
            <Link
              to={`/cases?claimId=${claim.id}`}
              className="rounded-md border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50"
            >
              Operational Cases →
            </Link>
          </div>
        }
      />

      {actionError && <ErrorBanner message={actionError} />}

      <div className="grid gap-6 lg:grid-cols-3">
        {/* Claim Summary */}
        <Card className="lg:col-span-2">
          <CardHeader>
            <CardTitle>Claim &amp; Coverage Details</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            <div className="grid gap-4 text-sm sm:grid-cols-2">
              <div>
                <p className="text-xs text-slate-500">Policyholder</p>
                <Link
                  to={`/customers/${claim.customerId}`}
                  className="font-medium text-blue-700 hover:underline"
                >
                  {claim.customerName} ({claim.customerCode})
                </Link>
              </div>
              <div>
                <p className="text-xs text-slate-500">Linked Policy</p>
                <Link
                  to={`/policies/${claim.policyId}`}
                  className="font-medium text-blue-700 hover:underline"
                >
                  {claim.policyNumber} — {claim.policyPlanName}
                </Link>
              </div>
              <div>
                <p className="text-xs text-slate-500">Claimed Amount</p>
                <p className="text-base font-semibold tabular-nums text-slate-900">
                  {formatCurrency(claim.claimedAmount)}
                </p>
              </div>
              <div>
                <p className="text-xs text-slate-500">Policy Coverage Limit</p>
                <p className="text-base font-semibold tabular-nums text-slate-700">
                  {formatCurrency(claim.policyCoverageAmount)}
                </p>
              </div>
              <div>
                <p className="text-xs text-slate-500">Incident Date</p>
                <p className="text-slate-800">{formatDate(claim.incidentDate)}</p>
              </div>
              <div>
                <p className="text-xs text-slate-500">Priority &amp; Approved Amount</p>
                <div className="mt-0.5 flex items-center gap-2">
                  <StatusBadge status={claim.priority} />
                  {claim.approvedAmount !== null && (
                    <span className="text-xs font-semibold text-emerald-700 tabular-nums">
                      Approved: {formatCurrency(claim.approvedAmount)}
                    </span>
                  )}
                </div>
              </div>
            </div>

            <div className="border-t border-slate-100 pt-3">
              <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                Incident Description
              </p>
              <p className="mt-1 whitespace-pre-wrap text-sm text-slate-800">{claim.description}</p>
            </div>
          </CardContent>
        </Card>

        {/* Lifecycle Controls & Assignment */}
        <div className="space-y-4">
          <Card>
            <CardHeader>
              <CardTitle className="flex items-center gap-2">
                <UserCheck className="h-4 w-4 text-slate-500" />
                Case Handler Assignment
              </CardTitle>
            </CardHeader>
            <CardContent className="space-y-3">
              <p className="text-xs text-slate-600">
                Current Assignee:{" "}
                <span className="font-semibold text-slate-900">
                  {claim.assignedToName ?? "Unassigned"}
                </span>
              </p>
              {canTransition && (
                <div className="space-y-2">
                  <select
                    aria-label="Assign claim handler"
                    className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                    value={effectiveAssignee}
                    onChange={(e) => setSelectedAssigneeId(e.target.value)}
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
                        rowVersion: claim.rowVersion,
                      })
                    }
                  >
                    {assignMutation.isPending ? "Saving..." : "Update Assignment"}
                  </Button>
                </div>
              )}
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Controlled Lifecycle Transitions</CardTitle>
            </CardHeader>
            <CardContent className="space-y-3">
              <div className="flex items-center gap-2">
                <span className="text-xs text-slate-500">Current Stage:</span>
                <StatusBadge status={claim.status} />
              </div>

              {canTransition && visibleTransitions.length > 0 ? (
                <div className="space-y-3 pt-1">
                  <div className="space-y-1">
                    <Label htmlFor="transition-reason">Transition Note / Reason</Label>
                    <textarea
                      id="transition-reason"
                      rows={2}
                      className="w-full rounded-md border border-slate-300 bg-white px-2.5 py-1.5 text-xs focus:border-slate-900 focus:outline-none"
                      placeholder="Document reason for stage transition..."
                      value={reason}
                      onChange={(e) => setReason(e.target.value)}
                    />
                  </div>
                  <div className="flex flex-col gap-2">
                    {visibleTransitions.map((nextStatus) => (
                      <Button
                        key={nextStatus}
                        size="sm"
                        variant={
                          nextStatus === "Rejected"
                            ? "danger"
                            : nextStatus === "Approved"
                              ? "primary"
                              : "secondary"
                        }
                        disabled={transitionMutation.isPending}
                        onClick={() =>
                          transitionMutation.mutate({
                            targetStatus: nextStatus,
                            reason: reason.trim() || undefined,
                            rowVersion: claim.rowVersion,
                          })
                        }
                      >
                        <ArrowRight className="h-3.5 w-3.5" />
                        Move to {nextStatus}
                      </Button>
                    ))}
                  </div>
                </div>
              ) : (
                <p className="text-xs text-slate-500">
                  {claim.allowedNextStatuses.length === 0
                    ? "This claim has reached its terminal Closed stage."
                    : "No permitted lifecycle transitions available for your current role."}
                </p>
              )}
            </CardContent>
          </Card>
        </div>
      </div>

      {/* Status History Timeline */}
      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            <History className="h-4 w-4 text-slate-500" />
            Claim Status History ({claim.statusHistory.length})
          </CardTitle>
        </CardHeader>
        <CardContent>
          <div className="space-y-3">
            {claim.statusHistory.map((item) => (
              <div
                key={item.id}
                className="flex flex-col justify-between gap-2 rounded-md border border-slate-100 bg-slate-50/70 px-4 py-3 sm:flex-row sm:items-center"
              >
                <div className="space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <StatusBadge status={item.fromStatus} />
                    <span className="text-xs text-slate-400">→</span>
                    <StatusBadge status={item.toStatus} />
                    <span className="text-xs font-medium text-slate-700">
                      by {item.changedByName}
                    </span>
                  </div>
                  {item.reason && <p className="text-xs text-slate-600">{item.reason}</p>}
                </div>
                <span className="text-xs text-slate-500 tabular-nums">
                  {new Date(item.changedAt).toLocaleString()}
                </span>
              </div>
            ))}
          </div>
        </CardContent>
      </Card>
    </div>
  );
}
