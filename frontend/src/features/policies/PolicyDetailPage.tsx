import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft } from "lucide-react";
import { useState } from "react";
import { Link, useParams } from "react-router-dom";
import { DataTable, type DataColumn } from "@/components/shared/DataTable";
import { ErrorBanner, LoadingState } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { useAuth } from "@/features/auth/AuthContext";
import type { CustomerClaimSummary } from "@/features/customers/customerTypes";
import { apiRequest } from "@/lib/api";
import { formatCurrency, formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type { PolicyDetail, PolicyStatus } from "./policyTypes";

export function PolicyDetailPage() {
  const { id } = useParams<{ id: string }>();
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canWrite = hasPermission(Permissions.PoliciesWrite);

  const [selectedStatus, setSelectedStatus] = useState<PolicyStatus | null>(null);
  const [statusError, setStatusError] = useState<string | null>(null);

  const policyQuery = useQuery({
    queryKey: ["policy", id],
    queryFn: () => apiRequest<PolicyDetail>(`/api/policies/${id}`),
    enabled: Boolean(id),
  });

  const statusMutation = useMutation({
    mutationFn: (payload: { status: PolicyStatus; rowVersion: string }) =>
      apiRequest<PolicyDetail>(`/api/policies/${id}/status`, {
        method: "PATCH",
        body: JSON.stringify(payload),
      }),
    onSuccess: async (updated) => {
      queryClient.setQueryData(["policy", id], updated);
      await queryClient.invalidateQueries({ queryKey: ["policies"] });
      setStatusError(null);
    },
    onError: (err) => {
      setStatusError(err instanceof Error ? err.message : "Unable to update policy status.");
    },
  });

  if (policyQuery.isLoading) {
    return <LoadingState message="Loading policy details..." />;
  }

  if (policyQuery.isError || !policyQuery.data) {
    return (
      <ErrorBanner
        message={
          policyQuery.error instanceof Error
            ? policyQuery.error.message
            : "Policy record not found."
        }
      />
    );
  }

  const policy = policyQuery.data;
  const effectiveStatus = selectedStatus ?? policy.status;

  const claimColumns: DataColumn<CustomerClaimSummary>[] = [
    {
      key: "claimNumber",
      header: "Claim Ref",
      render: (cl) => (
        <Link
          to={`/claims/${cl.id}`}
          className="font-mono text-xs font-semibold text-blue-700 hover:underline"
        >
          {cl.claimNumber}
        </Link>
      ),
    },
    { key: "title", header: "Title", render: (cl) => cl.title },
    {
      key: "claimedAmount",
      header: "Claimed",
      align: "right",
      render: (cl) => formatCurrency(cl.claimedAmount),
    },
    {
      key: "status",
      header: "Status",
      render: (cl) => <StatusBadge status={cl.status} />,
    },
  ];

  return (
    <div className="space-y-6">
      <div className="flex items-center gap-2 text-xs text-slate-600">
        <Link to="/policies" className="inline-flex items-center gap-1 hover:text-slate-900">
          <ArrowLeft className="h-3.5 w-3.5" />
          Back to Policies
        </Link>
      </div>

      <PageHeader
        title={`${policy.policyNumber} — ${policy.planName}`}
        description={`${policy.category} Insurance • Policyholder: ${policy.customerName} (${policy.customerCode})`}
        badgeText={policy.status}
      />

      <div className="grid gap-6 lg:grid-cols-3">
        <Card className="lg:col-span-2">
          <CardHeader>
            <CardTitle>Coverage &amp; Term Summary</CardTitle>
          </CardHeader>
          <CardContent className="grid gap-4 text-sm sm:grid-cols-2">
            <div>
              <p className="text-xs text-slate-500">Coverage Amount</p>
              <p className="text-base font-semibold tabular-nums text-slate-900">
                {formatCurrency(policy.coverageAmount)}
              </p>
            </div>
            <div>
              <p className="text-xs text-slate-500">Annual Premium</p>
              <p className="text-base font-semibold tabular-nums text-slate-900">
                {formatCurrency(policy.premiumAmount)}
              </p>
            </div>
            <div>
              <p className="text-xs text-slate-500">Policy Term</p>
              <p className="text-slate-800">
                {formatDate(policy.startDate)} – {formatDate(policy.expiryDate)}
              </p>
            </div>
            <div>
              <p className="text-xs text-slate-500">Policyholder Profile</p>
              <Link
                to={`/customers/${policy.customerId}`}
                className="font-medium text-blue-700 hover:underline"
              >
                {policy.customerName} ({policy.customerCode})
              </Link>
            </div>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Policy Lifecycle Status</CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            <StatusBadge status={policy.status} />
            {statusError && <ErrorBanner message={statusError} />}
            {canWrite && (
              <div className="space-y-2 pt-2">
                <select
                  aria-label="Update policy status"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  value={effectiveStatus}
                  onChange={(e) => setSelectedStatus(e.target.value as PolicyStatus)}
                >
                  <option value="Active">Active</option>
                  <option value="Expired">Expired</option>
                  <option value="Cancelled">Cancelled</option>
                  <option value="Lapsed">Lapsed</option>
                </select>
                <Button
                  className="w-full"
                  size="sm"
                  disabled={statusMutation.isPending}
                  onClick={() =>
                    statusMutation.mutate({
                      status: effectiveStatus,
                      rowVersion: policy.rowVersion,
                    })
                  }
                >
                  {statusMutation.isPending ? "Updating..." : "Save Policy Status"}
                </Button>
              </div>
            )}
          </CardContent>
        </Card>
      </div>

      <div className="space-y-3">
        <h2 className="text-sm font-semibold text-slate-900">
          Linked Claims ({policy.claims.length})
        </h2>
        <DataTable
          columns={claimColumns}
          data={policy.claims}
          rowKey={(cl) => cl.id}
          emptyTitle="No claims under this policy"
          emptyDescription="Claims registered against this policy will appear here."
        />
      </div>
    </div>
  );
}
