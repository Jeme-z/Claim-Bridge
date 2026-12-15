import { zodResolver } from "@hookform/resolvers/zod";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Plus, Search, X } from "lucide-react";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { Link } from "react-router-dom";
import { z } from "zod";
import { DataTable, type DataColumn } from "@/components/shared/DataTable";
import { ErrorBanner } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input, Label } from "@/components/ui/input";
import { useAuth } from "@/features/auth/AuthContext";
import type { CustomerListItem, PagedResult } from "@/features/customers/customerTypes";
import type { PolicyListItem } from "@/features/policies/policyTypes";
import { apiRequest } from "@/lib/api";
import { formatCurrency, formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type { ClaimDetail, ClaimListItem, ClaimPriority, ClaimStatus } from "./claimTypes";

const createClaimSchema = z.object({
  customerId: z.coerce.number().int().positive("Select a customer."),
  policyId: z.coerce.number().int().positive("Select an active policy."),
  title: z.string().min(3, "Claim title is required.").max(200),
  description: z.string().min(10, "Provide a brief incident description.").max(2000),
  incidentDate: z.string().min(1, "Incident date is required."),
  claimedAmount: z.coerce.number().positive("Claimed amount must be greater than zero."),
  priority: z.enum(["Low", "Medium", "High", "Critical"]),
  submitImmediately: z.boolean().default(true),
});

type CreateClaimForm = z.infer<typeof createClaimSchema>;

export function ClaimsPage() {
  const { user, hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canWrite = hasPermission(Permissions.ClaimsWrite);

  const [search, setSearch] = useState("");
  const [statusFilter, setStatusFilter] = useState<ClaimStatus | "">("");
  const [priorityFilter, setPriorityFilter] = useState<ClaimPriority | "">("");
  const [assignedToMe, setAssignedToMe] = useState(false);
  const [page, setPage] = useState(1);
  const [showCreateForm, setShowCreateForm] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);

  const queryParams = new URLSearchParams({
    page: String(page),
    pageSize: "10",
  });
  if (search.trim()) queryParams.set("search", search.trim());
  if (statusFilter) queryParams.set("status", statusFilter);
  if (priorityFilter) queryParams.set("priority", priorityFilter);
  if (assignedToMe && user) queryParams.set("assignedToUserId", String(user.id));

  const claimsQuery = useQuery({
    queryKey: ["claims", search, statusFilter, priorityFilter, assignedToMe, page],
    queryFn: () => apiRequest<PagedResult<ClaimListItem>>(`/api/claims?${queryParams}`),
  });

  const {
    register,
    handleSubmit,
    watch,
    reset,
    setValue,
    formState: { errors, isSubmitting },
  } = useForm<CreateClaimForm>({
    resolver: zodResolver(createClaimSchema),
    defaultValues: {
      priority: "Medium",
      incidentDate: new Date().toISOString().slice(0, 10),
      submitImmediately: true,
    },
  });

  const selectedCustomerId = watch("customerId");

  const customersQuery = useQuery({
    queryKey: ["claims-form-customers"],
    queryFn: () =>
      apiRequest<PagedResult<CustomerListItem>>("/api/customers?status=Active&page=1&pageSize=100"),
    enabled: showCreateForm && canWrite,
  });

  const policiesQuery = useQuery({
    queryKey: ["claims-form-policies", selectedCustomerId],
    queryFn: () =>
      apiRequest<PagedResult<PolicyListItem>>(
        `/api/policies?customerId=${selectedCustomerId}&status=Active&page=1&pageSize=100`
      ),
    enabled: showCreateForm && canWrite && Number(selectedCustomerId) > 0,
  });

  const createMutation = useMutation({
    mutationFn: (payload: CreateClaimForm) =>
      apiRequest<ClaimDetail>("/api/claims", {
        method: "POST",
        body: JSON.stringify(payload),
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["claims"] });
      reset();
      setFormError(null);
      setShowCreateForm(false);
    },
    onError: (err) => {
      setFormError(err instanceof Error ? err.message : "Failed to register claim.");
    },
  });

  const columns: DataColumn<ClaimListItem>[] = [
    {
      key: "claimNumber",
      header: "Claim Ref",
      render: (c) => (
        <Link
          to={`/claims/${c.id}`}
          className="font-mono text-xs font-semibold text-blue-700 hover:underline"
        >
          {c.claimNumber}
        </Link>
      ),
    },
    {
      key: "title",
      header: "Claim & Policy",
      render: (c) => (
        <div>
          <p className="font-medium text-slate-900">{c.title}</p>
          <p className="text-xs text-slate-500">
            {c.policyNumber} ({c.policyCategory})
          </p>
        </div>
      ),
    },
    {
      key: "customer",
      header: "Policyholder",
      render: (c) => (
        <div>
          <Link to={`/customers/${c.customerId}`} className="text-sm text-slate-800 hover:underline">
            {c.customerName}
          </Link>
          <p className="font-mono text-[11px] text-slate-500">{c.customerCode}</p>
        </div>
      ),
    },
    {
      key: "claimedAmount",
      header: "Claimed Amount",
      align: "right",
      render: (c) => formatCurrency(c.claimedAmount),
    },
    {
      key: "priority",
      header: "Priority",
      render: (c) => <StatusBadge status={c.priority} />,
    },
    {
      key: "status",
      header: "Lifecycle Status",
      render: (c) => <StatusBadge status={c.status} />,
    },
    {
      key: "assignee",
      header: "Assigned To",
      render: (c) => (
        <span className="text-xs text-slate-700">{c.assignedToName || "Unassigned"}</span>
      ),
    },
    {
      key: "incident",
      header: "Incident Date",
      render: (c) => <span className="text-xs text-slate-600">{formatDate(c.incidentDate)}</span>,
    },
  ];

  return (
    <div className="space-y-6">
      <PageHeader
        title="Claims Management"
        description="Register fictional insurance claims and track them through the controlled operational lifecycle."
        actions={
          canWrite && (
            <Button onClick={() => setShowCreateForm((prev) => !prev)}>
              {showCreateForm ? <X className="h-4 w-4" /> : <Plus className="h-4 w-4" />}
              {showCreateForm ? "Close Form" : "Register Claim"}
            </Button>
          )
        }
      />

      {showCreateForm && canWrite && (
        <Card>
          <CardHeader>
            <CardTitle>Register New Insurance Claim</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            {formError && <ErrorBanner message={formError} />}
            <form
              onSubmit={handleSubmit((values) => createMutation.mutate(values))}
              className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"
              noValidate
            >
              <div className="space-y-1">
                <Label htmlFor="clm-customer">Customer</Label>
                <select
                  id="clm-customer"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  {...register("customerId", {
                    onChange: () => setValue("policyId", 0),
                  })}
                >
                  <option value="">Select active customer...</option>
                  {(customersQuery.data?.items ?? []).map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.customerCode} — {c.fullName}
                    </option>
                  ))}
                </select>
                {errors.customerId && (
                  <p className="text-xs text-rose-600">{errors.customerId.message}</p>
                )}
              </div>

              <div className="space-y-1">
                <Label htmlFor="clm-policy">Active Policy</Label>
                <select
                  id="clm-policy"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  disabled={!selectedCustomerId}
                  {...register("policyId")}
                >
                  <option value="">Select active policy...</option>
                  {(policiesQuery.data?.items ?? []).map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.policyNumber} ({p.category} — Max {formatCurrency(p.coverageAmount)})
                    </option>
                  ))}
                </select>
                {errors.policyId && (
                  <p className="text-xs text-rose-600">{errors.policyId.message}</p>
                )}
              </div>

              <div className="space-y-1">
                <Label htmlFor="clm-priority">Priority</Label>
                <select
                  id="clm-priority"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  {...register("priority")}
                >
                  <option value="Low">Low</option>
                  <option value="Medium">Medium</option>
                  <option value="High">High</option>
                  <option value="Critical">Critical</option>
                </select>
              </div>

              <div className="space-y-1 sm:col-span-2">
                <Label htmlFor="clm-title">Claim Title</Label>
                <Input
                  id="clm-title"
                  placeholder="Front bumper collision repair claim"
                  {...register("title")}
                />
                {errors.title && <p className="text-xs text-rose-600">{errors.title.message}</p>}
              </div>

              <div className="grid grid-cols-2 gap-2">
                <div className="space-y-1">
                  <Label htmlFor="clm-incident">Incident Date</Label>
                  <Input id="clm-incident" type="date" {...register("incidentDate")} />
                </div>
                <div className="space-y-1">
                  <Label htmlFor="clm-amount">Claimed (INR)</Label>
                  <Input id="clm-amount" type="number" step="0.01" {...register("claimedAmount")} />
                  {errors.claimedAmount && (
                    <p className="text-xs text-rose-600">{errors.claimedAmount.message}</p>
                  )}
                </div>
              </div>

              <div className="space-y-1 sm:col-span-2 lg:col-span-3">
                <Label htmlFor="clm-desc">Incident Description</Label>
                <textarea
                  id="clm-desc"
                  rows={3}
                  className="w-full rounded-md border border-slate-300 bg-white px-3 py-2 text-sm focus:border-slate-900 focus:outline-none focus:ring-1 focus:ring-slate-900"
                  placeholder="Summarize incident details, location, and estimated loss..."
                  {...register("description")}
                />
                {errors.description && (
                  <p className="text-xs text-rose-600">{errors.description.message}</p>
                )}
              </div>

              <div className="flex flex-col gap-3 sm:col-span-2 sm:flex-row sm:items-center sm:justify-between lg:col-span-3">
                <label className="inline-flex items-center gap-2 text-xs font-medium text-slate-700">
                  <input type="checkbox" {...register("submitImmediately")} />
                  Submit claim immediately (uncheck to save as Draft)
                </label>
                <Button type="submit" disabled={isSubmitting || createMutation.isPending}>
                  {createMutation.isPending ? "Registering..." : "Create Claim"}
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
            aria-label="Search claims"
            placeholder="Search by claim ref, title, policy number, or customer..."
            className="pl-9"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
          />
        </div>
        <select
          aria-label="Filter by claim status"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm text-slate-800"
          value={statusFilter}
          onChange={(e) => {
            setStatusFilter(e.target.value as ClaimStatus | "");
            setPage(1);
          }}
        >
          <option value="">All Statuses</option>
          <option value="Draft">Draft</option>
          <option value="Submitted">Submitted</option>
          <option value="AwaitingDocuments">Awaiting Documents</option>
          <option value="UnderReview">Under Review</option>
          <option value="VerificationPending">Verification Pending</option>
          <option value="ApprovalPending">Approval Pending</option>
          <option value="Approved">Approved</option>
          <option value="Rejected">Rejected</option>
          <option value="Closed">Closed</option>
        </select>
        <select
          aria-label="Filter by claim priority"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm text-slate-800"
          value={priorityFilter}
          onChange={(e) => {
            setPriorityFilter(e.target.value as ClaimPriority | "");
            setPage(1);
          }}
        >
          <option value="">All Priorities</option>
          <option value="Low">Low</option>
          <option value="Medium">Medium</option>
          <option value="High">High</option>
          <option value="Critical">Critical</option>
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

      {claimsQuery.isError && (
        <ErrorBanner
          message={
            claimsQuery.error instanceof Error ? claimsQuery.error.message : "Failed to load claims."
          }
          onRetry={() => void claimsQuery.refetch()}
        />
      )}

      <DataTable
        columns={columns}
        data={claimsQuery.data?.items ?? []}
        rowKey={(c) => c.id}
        isLoading={claimsQuery.isLoading}
        emptyTitle="No claims registered"
        emptyDescription="Register a new claim against an active policy or clear active filters."
        page={claimsQuery.data?.page}
        totalPages={claimsQuery.data?.totalPages}
        onPageChange={setPage}
      />
    </div>
  );
}
