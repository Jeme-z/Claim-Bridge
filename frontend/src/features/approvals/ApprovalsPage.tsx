import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { CheckCircle2, Search, X } from "lucide-react";
import React, { useState } from "react";
import { Link } from "react-router-dom";
import { DataTable, type DataColumn } from "@/components/shared/DataTable";
import { ErrorBanner } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input, Label } from "@/components/ui/input";
import type { AssigneeOption, ClaimPriority } from "@/features/claims/claimTypes";
import type { PagedResult } from "@/features/customers/customerTypes";
import { apiRequest } from "@/lib/api";
import { formatCurrency } from "@/lib/formatters";
import type {
  ApprovalDecision,
  ApprovalHistoryItem,
  PendingApprovalClaim,
} from "./approvalTypes";

export function ApprovalsPage() {
  const queryClient = useQueryClient();

  const [pendingSearch, setPendingSearch] = useState("");
  const [priorityFilter, setPriorityFilter] = useState<ClaimPriority | "">("");
  const [pendingPage, setPendingPage] = useState(1);

  const [historySearch, setHistorySearch] = useState("");
  const [decisionFilter, setDecisionFilter] = useState<ApprovalDecision | "">("");
  const [historyPage, setHistoryPage] = useState(1);

  const [selectedClaim, setSelectedClaim] = useState<PendingApprovalClaim | null>(null);
  const [decision, setDecision] = useState<ApprovalDecision>("Approved");
  const [decisionAmount, setDecisionAmount] = useState("");
  const [mandatoryReason, setMandatoryReason] = useState("");
  const [reviewerId, setReviewerId] = useState("");
  const [actionError, setActionError] = useState<string | null>(null);

  const pendingParams = new URLSearchParams({ page: String(pendingPage), pageSize: "10" });
  if (pendingSearch.trim()) pendingParams.set("search", pendingSearch.trim());
  if (priorityFilter) pendingParams.set("priority", priorityFilter);

  const historyParams = new URLSearchParams({ page: String(historyPage), pageSize: "10" });
  if (historySearch.trim()) historyParams.set("search", historySearch.trim());
  if (decisionFilter) historyParams.set("decision", decisionFilter);

  const pendingQuery = useQuery({
    queryKey: ["approvals-pending", pendingSearch, priorityFilter, pendingPage],
    queryFn: () =>
      apiRequest<PagedResult<PendingApprovalClaim>>(`/api/approvals/pending?${pendingParams}`),
  });

  const historyQuery = useQuery({
    queryKey: ["approvals-history", historySearch, decisionFilter, historyPage],
    queryFn: () =>
      apiRequest<PagedResult<ApprovalHistoryItem>>(`/api/approvals/history?${historyParams}`),
  });

  const reviewersQuery = useQuery({
    queryKey: ["approval-reviewers"],
    queryFn: () => apiRequest<AssigneeOption[]>("/api/approvals/reviewers"),
  });

  const assignReviewerMutation = useMutation({
    mutationFn: (payload: { claimId: number; reviewerUserId: number | null; rowVersion: string }) =>
      apiRequest<PendingApprovalClaim>(`/api/approvals/${payload.claimId}/assign-reviewer`, {
        method: "PATCH",
        body: JSON.stringify({
          reviewerUserId: payload.reviewerUserId,
          rowVersion: payload.rowVersion,
        }),
      }),
    onSuccess: async (updated) => {
      setSelectedClaim(updated);
      await queryClient.invalidateQueries({ queryKey: ["approvals-pending"] });
      setActionError(null);
    },
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to assign reviewer."),
  });

  const decideMutation = useMutation({
    mutationFn: (payload: {
      claimId: number;
      decision: ApprovalDecision;
      decisionAmount: number | null;
      mandatoryReason: string;
      rowVersion: string;
    }) =>
      apiRequest<ApprovalHistoryItem>(`/api/approvals/${payload.claimId}/decide`, {
        method: "POST",
        body: JSON.stringify({
          decision: payload.decision,
          decisionAmount: payload.decisionAmount,
          mandatoryReason: payload.mandatoryReason,
          rowVersion: payload.rowVersion,
        }),
      }),
    onSuccess: async () => {
      setSelectedClaim(null);
      setMandatoryReason("");
      setDecisionAmount("");
      setActionError(null);
      await queryClient.invalidateQueries({ queryKey: ["approvals-pending"] });
      await queryClient.invalidateQueries({ queryKey: ["approvals-history"] });
      await queryClient.invalidateQueries({ queryKey: ["claims"] });
    },
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to record decision."),
  });

  const openDecisionPanel = (item: PendingApprovalClaim) => {
    setSelectedClaim(item);
    setDecision("Approved");
    setDecisionAmount(String(item.claimedAmount));
    setReviewerId(item.assignedReviewerUserId ? String(item.assignedReviewerUserId) : "");
    setMandatoryReason("");
    setActionError(null);
  };

  const handleDecisionSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedClaim) return;
    if (mandatoryReason.trim().length < 5) {
      setActionError("Provide a mandatory decision reason (at least 5 characters).");
      return;
    }

    const parsedAmount = decision === "Approved" ? Number(decisionAmount) : null;
    if (decision === "Approved" && (!parsedAmount || parsedAmount <= 0)) {
      setActionError("Approved payout amount must be greater than zero.");
      return;
    }

    decideMutation.mutate({
      claimId: selectedClaim.claimId,
      decision,
      decisionAmount: parsedAmount,
      mandatoryReason: mandatoryReason.trim(),
      rowVersion: selectedClaim.rowVersion,
    });
  };

  const pendingColumns: DataColumn<PendingApprovalClaim>[] = [
    {
      key: "claimNumber",
      header: "Claim Ref",
      render: (c) => (
        <Link
          to={`/claims/${c.claimId}`}
          className="font-mono text-xs font-semibold text-blue-700 hover:underline"
        >
          {c.claimNumber}
        </Link>
      ),
    },
    {
      key: "title",
      header: "Claim & Policyholder",
      render: (c) => (
        <div>
          <p className="font-medium text-slate-900">{c.title}</p>
          <p className="text-xs text-slate-500">
            {c.customerName} • {c.policyNumber} ({c.policyCategory})
          </p>
        </div>
      ),
    },
    {
      key: "claimedAmount",
      header: "Claimed / Max Coverage",
      align: "right",
      render: (c) => (
        <div className="text-xs">
          <p className="font-semibold text-slate-900">{formatCurrency(c.claimedAmount)}</p>
          <p className="text-slate-500">Max {formatCurrency(c.policyCoverageAmount)}</p>
        </div>
      ),
    },
    {
      key: "docs",
      header: "Verified Docs",
      align: "right",
      render: (c) => (
        <span className="text-xs text-slate-700">
          {c.verifiedDocumentCount} / {c.totalDocumentCount}
        </span>
      ),
    },
    {
      key: "priority",
      header: "Priority",
      render: (c) => <StatusBadge status={c.priority} />,
    },
    {
      key: "reviewer",
      header: "Assigned Reviewer",
      render: (c) => (
        <span className="text-xs text-slate-700">{c.assignedReviewerName || "Unassigned"}</span>
      ),
    },
    {
      key: "actions",
      header: "Action",
      align: "right",
      render: (c) => (
        <Button size="sm" onClick={() => openDecisionPanel(c)}>
          <CheckCircle2 className="h-3.5 w-3.5" />
          Review &amp; Decide
        </Button>
      ),
    },
  ];

  const historyColumns: DataColumn<ApprovalHistoryItem>[] = [
    {
      key: "claim",
      header: "Claim",
      render: (h) => (
        <div>
          <Link
            to={`/claims/${h.claimId}`}
            className="font-mono text-xs font-semibold text-blue-700 hover:underline"
          >
            {h.claimNumber}
          </Link>
          <p className="text-xs text-slate-500">{h.customerName}</p>
        </div>
      ),
    },
    {
      key: "decision",
      header: "Decision",
      render: (h) => <StatusBadge status={h.decision} />,
    },
    {
      key: "amount",
      header: "Approved Amount",
      align: "right",
      render: (h) =>
        h.decisionAmount !== null ? formatCurrency(h.decisionAmount) : <span className="text-slate-400">—</span>,
    },
    {
      key: "reviewer",
      header: "Approver",
      render: (h) => <span className="text-xs font-medium text-slate-800">{h.reviewerName}</span>,
    },
    {
      key: "reason",
      header: "Mandatory Reason",
      render: (h) => <span className="text-xs text-slate-700">{h.mandatoryReason}</span>,
    },
    {
      key: "decidedAt",
      header: "Decided (UTC)",
      render: (h) => (
        <span className="text-xs text-slate-500 tabular-nums">
          {new Date(h.decidedAt).toLocaleString()}
        </span>
      ),
    },
  ];

  return (
    <div className="space-y-8">
      <PageHeader
        title="Claim Approval Workflows"
        description="Assign authorized reviewers and record human approval, rejection, or return-for-review decisions."
      />

      {selectedClaim && (
        <Card className="border-slate-300">
          <CardHeader className="flex flex-row items-center justify-between">
            <CardTitle>
              Decision Panel — {selectedClaim.claimNumber} ({selectedClaim.title})
            </CardTitle>
            <button
              type="button"
              aria-label="Close decision panel"
              onClick={() => setSelectedClaim(null)}
              className="rounded p-1 text-slate-500 hover:bg-slate-100"
            >
              <X className="h-4 w-4" />
            </button>
          </CardHeader>
          <CardContent className="space-y-4">
            {actionError && <ErrorBanner message={actionError} />}

            <div className="grid gap-4 rounded border border-slate-100 bg-slate-50 p-3 text-xs sm:grid-cols-4">
              <div>
                <p className="text-slate-500">Policyholder</p>
                <p className="font-semibold text-slate-900">{selectedClaim.customerName}</p>
              </div>
              <div>
                <p className="text-slate-500">Claimed Amount</p>
                <p className="font-semibold tabular-nums text-slate-900">
                  {formatCurrency(selectedClaim.claimedAmount)}
                </p>
              </div>
              <div>
                <p className="text-slate-500">Policy Coverage</p>
                <p className="font-semibold tabular-nums text-slate-900">
                  {formatCurrency(selectedClaim.policyCoverageAmount)}
                </p>
              </div>
              <div>
                <p className="text-slate-500">Verified Documents</p>
                <p className="font-semibold text-slate-900">
                  {selectedClaim.verifiedDocumentCount} of {selectedClaim.totalDocumentCount} verified
                </p>
              </div>
            </div>

            <div className="grid gap-4 border-b border-slate-100 pb-4 sm:grid-cols-3">
              <div className="space-y-1 sm:col-span-2">
                <Label htmlFor="apr-reviewer">Assign Eligible Reviewer</Label>
                <select
                  id="apr-reviewer"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  value={reviewerId}
                  onChange={(e) => setReviewerId(e.target.value)}
                >
                  <option value="">Unassigned</option>
                  {(reviewersQuery.data ?? []).map((rev) => (
                    <option key={rev.id} value={rev.id}>
                      {rev.fullName} ({rev.jobTitle})
                    </option>
                  ))}
                </select>
              </div>
              <div className="flex items-end">
                <Button
                  type="button"
                  variant="secondary"
                  className="w-full"
                  disabled={assignReviewerMutation.isPending}
                  onClick={() =>
                    assignReviewerMutation.mutate({
                      claimId: selectedClaim.claimId,
                      reviewerUserId: reviewerId ? Number(reviewerId) : null,
                      rowVersion: selectedClaim.rowVersion,
                    })
                  }
                >
                  Save Reviewer
                </Button>
              </div>
            </div>

            <form onSubmit={handleDecisionSubmit} className="grid gap-4 sm:grid-cols-2">
              <div className="space-y-1">
                <Label htmlFor="apr-decision">Approval Decision</Label>
                <select
                  id="apr-decision"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  value={decision}
                  onChange={(e) => setDecision(e.target.value as ApprovalDecision)}
                >
                  <option value="Approved">Approve Claim</option>
                  <option value="ReturnedForReview">Return for Review</option>
                  <option value="Rejected">Reject Claim</option>
                </select>
              </div>

              <div className="space-y-1">
                <Label htmlFor="apr-amount">Approved Payout Amount (INR)</Label>
                <Input
                  id="apr-amount"
                  type="number"
                  step="0.01"
                  disabled={decision !== "Approved"}
                  value={decision === "Approved" ? decisionAmount : ""}
                  onChange={(e) => setDecisionAmount(e.target.value)}
                />
              </div>

              <div className="space-y-1 sm:col-span-2">
                <Label htmlFor="apr-reason">Mandatory Decision Reason</Label>
                <textarea
                  id="apr-reason"
                  rows={2}
                  className="w-full rounded-md border border-slate-300 px-3 py-2 text-sm"
                  placeholder="Document justification for approval, rejection, or return..."
                  value={mandatoryReason}
                  onChange={(e) => setMandatoryReason(e.target.value)}
                />
              </div>

              <div className="flex justify-end gap-2 sm:col-span-2">
                <Button
                  type="submit"
                  variant={decision === "Rejected" ? "danger" : "primary"}
                  disabled={decideMutation.isPending}
                >
                  {decideMutation.isPending ? "Recording..." : `Confirm ${decision}`}
                </Button>
              </div>
            </form>
          </CardContent>
        </Card>
      )}

      {/* Pending Queue */}
      <div className="space-y-3">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <h2 className="text-sm font-semibold text-slate-900">Pending Approval Queue</h2>
          <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
            <div className="relative">
              <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
              <Input
                aria-label="Search pending approvals"
                placeholder="Search pending claims..."
                className="pl-9 sm:w-64"
                value={pendingSearch}
                onChange={(e) => {
                  setPendingSearch(e.target.value);
                  setPendingPage(1);
                }}
              />
            </div>
            <select
              aria-label="Filter pending by priority"
              className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm"
              value={priorityFilter}
              onChange={(e) => {
                setPriorityFilter(e.target.value as ClaimPriority | "");
                setPendingPage(1);
              }}
            >
              <option value="">All Priorities</option>
              <option value="Low">Low</option>
              <option value="Medium">Medium</option>
              <option value="High">High</option>
              <option value="Critical">Critical</option>
            </select>
          </div>
        </div>

        {pendingQuery.isError && <ErrorBanner message="Failed to load pending approval queue." />}

        <DataTable
          columns={pendingColumns}
          data={pendingQuery.data?.items ?? []}
          rowKey={(c) => c.claimId}
          isLoading={pendingQuery.isLoading}
          emptyTitle="No claims awaiting approval"
          emptyDescription="Claims progressed to ApprovalPending will appear in this queue."
          page={pendingQuery.data?.page}
          totalPages={pendingQuery.data?.totalPages}
          onPageChange={setPendingPage}
        />
      </div>

      {/* Decision History */}
      <div className="space-y-3">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <h2 className="text-sm font-semibold text-slate-900">Approval Decision History</h2>
          <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
            <div className="relative">
              <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
              <Input
                aria-label="Search approval history"
                placeholder="Search claim, customer, or reason..."
                className="pl-9 sm:w-64"
                value={historySearch}
                onChange={(e) => {
                  setHistorySearch(e.target.value);
                  setHistoryPage(1);
                }}
              />
            </div>
            <select
              aria-label="Filter history by decision"
              className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm"
              value={decisionFilter}
              onChange={(e) => {
                setDecisionFilter(e.target.value as ApprovalDecision | "");
                setHistoryPage(1);
              }}
            >
              <option value="">All Decisions</option>
              <option value="Approved">Approved</option>
              <option value="Rejected">Rejected</option>
              <option value="ReturnedForReview">Returned For Review</option>
            </select>
          </div>
        </div>

        {historyQuery.isError && <ErrorBanner message="Failed to load approval history." />}

        <DataTable
          columns={historyColumns}
          data={historyQuery.data?.items ?? []}
          rowKey={(h) => h.id}
          isLoading={historyQuery.isLoading}
          emptyTitle="No approval decisions recorded"
          emptyDescription="Completed claim approval and rejection decisions will appear here."
          page={historyQuery.data?.page}
          totalPages={historyQuery.data?.totalPages}
          onPageChange={setHistoryPage}
        />
      </div>
    </div>
  );
}
