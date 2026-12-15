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
import { apiRequest } from "@/lib/api";
import { formatCurrency, formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type {
  CustomerClaimSummary,
  CustomerDetail,
  CustomerPolicySummary,
  CustomerStatus,
  KycStatus,
} from "./customerTypes";

export function CustomerDetailPage() {
  const { id } = useParams<{ id: string }>();
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canWrite = hasPermission(Permissions.CustomersWrite);

  const [selectedStatus, setSelectedStatus] = useState<CustomerStatus | null>(null);
  const [selectedKyc, setSelectedKyc] = useState<KycStatus | null>(null);
  const [statusError, setStatusError] = useState<string | null>(null);

  const customerQuery = useQuery({
    queryKey: ["customer", id],
    queryFn: () => apiRequest<CustomerDetail>(`/api/customers/${id}`),
    enabled: Boolean(id),
  });

  const statusMutation = useMutation({
    mutationFn: (payload: { status: CustomerStatus; kycStatus: KycStatus }) =>
      apiRequest<CustomerDetail>(`/api/customers/${id}/status`, {
        method: "PATCH",
        body: JSON.stringify(payload),
      }),
    onSuccess: async (updated) => {
      queryClient.setQueryData(["customer", id], updated);
      await queryClient.invalidateQueries({ queryKey: ["customers"] });
      setStatusError(null);
    },
    onError: (err) => {
      setStatusError(err instanceof Error ? err.message : "Unable to update status.");
    },
  });

  if (customerQuery.isLoading) {
    return <LoadingState message="Loading customer profile..." />;
  }

  if (customerQuery.isError || !customerQuery.data) {
    return (
      <ErrorBanner
        message={
          customerQuery.error instanceof Error
            ? customerQuery.error.message
            : "Customer record not found."
        }
      />
    );
  }

  const customer = customerQuery.data;
  const effectiveStatus = selectedStatus ?? customer.status;
  const effectiveKyc = selectedKyc ?? customer.kycStatus;

  const policyColumns: DataColumn<CustomerPolicySummary>[] = [
    {
      key: "policyNumber",
      header: "Policy Number",
      render: (p) => (
        <Link
          to={`/policies/${p.id}`}
          className="font-mono text-xs font-semibold text-blue-700 hover:underline"
        >
          {p.policyNumber}
        </Link>
      ),
    },
    { key: "category", header: "Category", render: (p) => p.category },
    { key: "planName", header: "Plan", render: (p) => p.planName },
    {
      key: "coverage",
      header: "Coverage",
      align: "right",
      render: (p) => formatCurrency(p.coverageAmount),
    },
    {
      key: "premium",
      header: "Premium",
      align: "right",
      render: (p) => formatCurrency(p.premiumAmount),
    },
    {
      key: "expiry",
      header: "Expires",
      render: (p) => formatDate(p.expiryDate),
    },
    {
      key: "status",
      header: "Status",
      render: (p) => <StatusBadge status={p.status} />,
    },
  ];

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
    { key: "policyNumber", header: "Policy", render: (cl) => cl.policyNumber },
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
        <Link to="/customers" className="inline-flex items-center gap-1 hover:text-slate-900">
          <ArrowLeft className="h-3.5 w-3.5" />
          Back to Customers
        </Link>
      </div>

      <PageHeader
        title={customer.fullName}
        description={`Customer Code: ${customer.customerCode} • Registered ${formatDate(customer.createdAt)}`}
        badgeText={customer.status}
      />

      <div className="grid gap-6 lg:grid-cols-3">
        <Card className="lg:col-span-2">
          <CardHeader>
            <CardTitle>Contact &amp; Address Profile</CardTitle>
          </CardHeader>
          <CardContent className="grid gap-3 text-sm sm:grid-cols-2">
            <div>
              <p className="text-xs text-slate-500">Email</p>
              <p className="font-medium text-slate-900">{customer.email}</p>
            </div>
            <div>
              <p className="text-xs text-slate-500">Phone</p>
              <p className="font-medium text-slate-900">{customer.phone}</p>
            </div>
            <div className="sm:col-span-2">
              <p className="text-xs text-slate-500">Address</p>
              <p className="text-slate-800">
                {[customer.addressLine, customer.city, customer.state, customer.postalCode]
                  .filter(Boolean)
                  .join(", ") || "—"}
              </p>
            </div>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Account &amp; KYC Status</CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            <div className="flex items-center gap-2">
              <StatusBadge status={customer.status} />
              <StatusBadge status={`KYC: ${customer.kycStatus}`} />
            </div>
            {statusError && <ErrorBanner message={statusError} />}
            {canWrite && (
              <div className="space-y-2 pt-2">
                <select
                  aria-label="Update customer status"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  value={effectiveStatus}
                  onChange={(e) => setSelectedStatus(e.target.value as CustomerStatus)}
                >
                  <option value="Active">Active</option>
                  <option value="Inactive">Inactive</option>
                  <option value="Suspended">Suspended</option>
                </select>
                <select
                  aria-label="Update KYC status"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  value={effectiveKyc}
                  onChange={(e) => setSelectedKyc(e.target.value as KycStatus)}
                >
                  <option value="Pending">Pending</option>
                  <option value="Verified">Verified</option>
                  <option value="Rejected">Rejected</option>
                </select>
                <Button
                  className="w-full"
                  size="sm"
                  disabled={statusMutation.isPending}
                  onClick={() =>
                    statusMutation.mutate({ status: effectiveStatus, kycStatus: effectiveKyc })
                  }
                >
                  {statusMutation.isPending ? "Saving..." : "Update Status"}
                </Button>
              </div>
            )}
          </CardContent>
        </Card>
      </div>

      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="text-sm font-semibold text-slate-900">
            Policy History ({customer.policies.length})
          </h2>
          {hasPermission(Permissions.PoliciesWrite) && (
            <Link
              to={`/policies?customerId=${customer.id}`}
              className="text-xs font-medium text-blue-700 hover:underline"
            >
              View or Issue Policies →
            </Link>
          )}
        </div>
        <DataTable
          columns={policyColumns}
          data={customer.policies}
          rowKey={(p) => p.id}
          emptyTitle="No policies linked"
          emptyDescription="No insurance policies have been issued for this customer yet."
        />
      </div>

      <div className="space-y-3">
        <h2 className="text-sm font-semibold text-slate-900">
          Claim History ({customer.claims.length})
        </h2>
        <DataTable
          columns={claimColumns}
          data={customer.claims}
          rowKey={(cl) => cl.id}
          emptyTitle="No claims recorded"
          emptyDescription="Claims filed under this customer's policies will appear here."
        />
      </div>
    </div>
  );
}
