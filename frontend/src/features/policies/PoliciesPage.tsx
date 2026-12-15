import { zodResolver } from "@hookform/resolvers/zod";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Plus, Search, X } from "lucide-react";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { Link, useSearchParams } from "react-router-dom";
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
import { apiRequest } from "@/lib/api";
import { formatCurrency, formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type { PolicyCategory, PolicyDetail, PolicyListItem, PolicyStatus } from "./policyTypes";

const createPolicySchema = z
  .object({
    customerId: z.coerce.number().int().positive("Select a customer."),
    category: z.enum(["Motor", "Health", "Property", "Travel"]),
    planName: z.string().min(2, "Plan name is required.").max(150),
    coverageAmount: z.coerce.number().positive("Coverage amount must be positive."),
    premiumAmount: z.coerce.number().positive("Premium amount must be positive."),
    startDate: z.string().min(1, "Start date is required."),
    expiryDate: z.string().min(1, "Expiry date is required."),
  })
  .refine((v) => new Date(v.expiryDate) > new Date(v.startDate), {
    message: "Expiry date must be after start date.",
    path: ["expiryDate"],
  });

type CreatePolicyForm = z.infer<typeof createPolicySchema>;

export function PoliciesPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const [searchParams] = useSearchParams();
  const canWrite = hasPermission(Permissions.PoliciesWrite);

  const initialCustomerId = searchParams.get("customerId") ?? "";

  const [search, setSearch] = useState("");
  const [categoryFilter, setCategoryFilter] = useState<PolicyCategory | "">("");
  const [statusFilter, setStatusFilter] = useState<PolicyStatus | "">("");
  const [page, setPage] = useState(1);
  const [showCreateForm, setShowCreateForm] = useState(Boolean(initialCustomerId));
  const [formError, setFormError] = useState<string | null>(null);

  const queryParams = new URLSearchParams({
    page: String(page),
    pageSize: "10",
  });
  if (search.trim()) queryParams.set("search", search.trim());
  if (categoryFilter) queryParams.set("category", categoryFilter);
  if (statusFilter) queryParams.set("status", statusFilter);
  if (initialCustomerId) queryParams.set("customerId", initialCustomerId);

  const policiesQuery = useQuery({
    queryKey: ["policies", search, categoryFilter, statusFilter, initialCustomerId, page],
    queryFn: () => apiRequest<PagedResult<PolicyListItem>>(`/api/policies?${queryParams}`),
  });

  const customersDropdownQuery = useQuery({
    queryKey: ["customers-dropdown"],
    queryFn: () =>
      apiRequest<PagedResult<CustomerListItem>>("/api/customers?status=Active&page=1&pageSize=100"),
    enabled: showCreateForm && canWrite,
  });

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<CreatePolicyForm>({
    resolver: zodResolver(createPolicySchema),
    defaultValues: {
      customerId: initialCustomerId ? Number(initialCustomerId) : undefined,
      category: "Motor",
      startDate: new Date().toISOString().slice(0, 10),
      expiryDate: new Date(Date.now() + 365 * 86_400_000).toISOString().slice(0, 10),
    },
  });

  const createMutation = useMutation({
    mutationFn: (payload: CreatePolicyForm) =>
      apiRequest<PolicyDetail>("/api/policies", {
        method: "POST",
        body: JSON.stringify(payload),
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["policies"] });
      await queryClient.invalidateQueries({ queryKey: ["customers"] });
      reset();
      setFormError(null);
      setShowCreateForm(false);
    },
    onError: (err) => {
      setFormError(err instanceof Error ? err.message : "Failed to issue policy.");
    },
  });

  const columns: DataColumn<PolicyListItem>[] = [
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
    {
      key: "customer",
      header: "Policyholder",
      render: (p) => (
        <div>
          <Link to={`/customers/${p.customerId}`} className="font-medium text-slate-900 hover:underline">
            {p.customerName}
          </Link>
          <p className="font-mono text-[11px] text-slate-500">{p.customerCode}</p>
        </div>
      ),
    },
    {
      key: "category",
      header: "Category / Plan",
      render: (p) => (
        <div>
          <span className="text-xs font-semibold text-slate-800">{p.category}</span>
          <p className="text-xs text-slate-500">{p.planName}</p>
        </div>
      ),
    },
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
      key: "term",
      header: "Policy Term",
      render: (p) => (
        <span className="text-xs text-slate-600 tabular-nums">
          {formatDate(p.startDate)} – {formatDate(p.expiryDate)}
        </span>
      ),
    },
    {
      key: "status",
      header: "Status",
      render: (p) => <StatusBadge status={p.status} />,
    },
  ];

  return (
    <div className="space-y-6">
      <PageHeader
        title="Insurance Policy Management"
        description="Manage Motor, Health, Property, and Travel policies with decimal coverage precision."
        actions={
          canWrite && (
            <Button onClick={() => setShowCreateForm((prev) => !prev)}>
              {showCreateForm ? <X className="h-4 w-4" /> : <Plus className="h-4 w-4" />}
              {showCreateForm ? "Close Form" : "Issue Policy"}
            </Button>
          )
        }
      />

      {showCreateForm && canWrite && (
        <Card>
          <CardHeader>
            <CardTitle>Issue Fictional Insurance Policy</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            {formError && <ErrorBanner message={formError} />}
            <form
              onSubmit={handleSubmit((values) => createMutation.mutate(values))}
              className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"
              noValidate
            >
              <div className="space-y-1">
                <Label htmlFor="pol-customer">Customer</Label>
                <select
                  id="pol-customer"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  {...register("customerId")}
                >
                  <option value="">Select active customer...</option>
                  {(customersDropdownQuery.data?.items ?? []).map((c) => (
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
                <Label htmlFor="pol-category">Category</Label>
                <select
                  id="pol-category"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  {...register("category")}
                >
                  <option value="Motor">Motor Insurance</option>
                  <option value="Health">Health Insurance</option>
                  <option value="Property">Property Insurance</option>
                  <option value="Travel">Travel Insurance</option>
                </select>
              </div>

              <div className="space-y-1">
                <Label htmlFor="pol-plan">Plan Name</Label>
                <Input id="pol-plan" placeholder="Comprehensive Shield Plus" {...register("planName")} />
                {errors.planName && (
                  <p className="text-xs text-rose-600">{errors.planName.message}</p>
                )}
              </div>

              <div className="space-y-1">
                <Label htmlFor="pol-coverage">Coverage Amount (INR)</Label>
                <Input id="pol-coverage" type="number" step="0.01" {...register("coverageAmount")} />
                {errors.coverageAmount && (
                  <p className="text-xs text-rose-600">{errors.coverageAmount.message}</p>
                )}
              </div>

              <div className="space-y-1">
                <Label htmlFor="pol-premium">Annual Premium (INR)</Label>
                <Input id="pol-premium" type="number" step="0.01" {...register("premiumAmount")} />
                {errors.premiumAmount && (
                  <p className="text-xs text-rose-600">{errors.premiumAmount.message}</p>
                )}
              </div>

              <div className="grid grid-cols-2 gap-2">
                <div className="space-y-1">
                  <Label htmlFor="pol-start">Start Date</Label>
                  <Input id="pol-start" type="date" {...register("startDate")} />
                </div>
                <div className="space-y-1">
                  <Label htmlFor="pol-expiry">Expiry Date</Label>
                  <Input id="pol-expiry" type="date" {...register("expiryDate")} />
                  {errors.expiryDate && (
                    <p className="text-xs text-rose-600">{errors.expiryDate.message}</p>
                  )}
                </div>
              </div>

              <div className="flex justify-end sm:col-span-2 lg:col-span-3">
                <Button type="submit" disabled={isSubmitting || createMutation.isPending}>
                  {createMutation.isPending ? "Issuing..." : "Issue Policy"}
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
            aria-label="Search policies"
            placeholder="Search by policy number, plan, or customer..."
            className="pl-9"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
          />
        </div>
        <select
          aria-label="Filter by policy category"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm text-slate-800"
          value={categoryFilter}
          onChange={(e) => {
            setCategoryFilter(e.target.value as PolicyCategory | "");
            setPage(1);
          }}
        >
          <option value="">All Categories</option>
          <option value="Motor">Motor</option>
          <option value="Health">Health</option>
          <option value="Property">Property</option>
          <option value="Travel">Travel</option>
        </select>
        <select
          aria-label="Filter by policy status"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm text-slate-800"
          value={statusFilter}
          onChange={(e) => {
            setStatusFilter(e.target.value as PolicyStatus | "");
            setPage(1);
          }}
        >
          <option value="">All Statuses</option>
          <option value="Active">Active</option>
          <option value="Expired">Expired</option>
          <option value="Cancelled">Cancelled</option>
          <option value="Lapsed">Lapsed</option>
        </select>
      </div>

      {policiesQuery.isError && (
        <ErrorBanner
          message={
            policiesQuery.error instanceof Error
              ? policiesQuery.error.message
              : "Failed to load policies."
          }
          onRetry={() => void policiesQuery.refetch()}
        />
      )}

      <DataTable
        columns={columns}
        data={policiesQuery.data?.items ?? []}
        rowKey={(p) => p.id}
        isLoading={policiesQuery.isLoading}
        emptyTitle="No policies found"
        emptyDescription="Issue a policy to an active customer or adjust active filters."
        page={policiesQuery.data?.page}
        totalPages={policiesQuery.data?.totalPages}
        onPageChange={setPage}
      />
    </div>
  );
}
