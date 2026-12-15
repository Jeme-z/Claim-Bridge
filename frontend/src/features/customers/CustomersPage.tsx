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
import { apiRequest } from "@/lib/api";
import { formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type {
  CustomerDetail,
  CustomerListItem,
  CustomerStatus,
  KycStatus,
  PagedResult,
} from "./customerTypes";

const createCustomerSchema = z.object({
  fullName: z.string().min(2, "Full name is required.").max(150),
  email: z.string().email("Valid email address is required.").max(200),
  phone: z.string().min(7, "Phone number is required.").max(32),
  addressLine: z.string().max(250).optional(),
  city: z.string().max(100).optional(),
  state: z.string().max(100).optional(),
  postalCode: z.string().max(20).optional(),
});

type CreateCustomerForm = z.infer<typeof createCustomerSchema>;

export function CustomersPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canWrite = hasPermission(Permissions.CustomersWrite);

  const [search, setSearch] = useState("");
  const [statusFilter, setStatusFilter] = useState<CustomerStatus | "">("");
  const [kycFilter, setKycFilter] = useState<KycStatus | "">("");
  const [page, setPage] = useState(1);
  const [showCreateForm, setShowCreateForm] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);

  const queryParams = new URLSearchParams({
    page: String(page),
    pageSize: "10",
  });
  if (search.trim()) queryParams.set("search", search.trim());
  if (statusFilter) queryParams.set("status", statusFilter);
  if (kycFilter) queryParams.set("kycStatus", kycFilter);

  const customersQuery = useQuery({
    queryKey: ["customers", search, statusFilter, kycFilter, page],
    queryFn: () => apiRequest<PagedResult<CustomerListItem>>(`/api/customers?${queryParams}`),
  });

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<CreateCustomerForm>({
    resolver: zodResolver(createCustomerSchema),
  });

  const createMutation = useMutation({
    mutationFn: (payload: CreateCustomerForm) =>
      apiRequest<CustomerDetail>("/api/customers", {
        method: "POST",
        body: JSON.stringify(payload),
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["customers"] });
      reset();
      setFormError(null);
      setShowCreateForm(false);
    },
    onError: (err) => {
      setFormError(err instanceof Error ? err.message : "Failed to register customer.");
    },
  });

  const columns: DataColumn<CustomerListItem>[] = [
    {
      key: "code",
      header: "Customer Code",
      render: (c) => (
        <Link
          to={`/customers/${c.id}`}
          className="font-mono text-xs font-semibold text-blue-700 hover:underline"
        >
          {c.customerCode}
        </Link>
      ),
    },
    {
      key: "name",
      header: "Customer Name",
      render: (c) => (
        <div>
          <p className="font-medium text-slate-900">{c.fullName}</p>
          <p className="text-xs text-slate-500">{c.email}</p>
        </div>
      ),
    },
    {
      key: "phone",
      header: "Phone & Location",
      render: (c) => (
        <div className="text-xs">
          <p className="text-slate-800">{c.phone}</p>
          <p className="text-slate-500">{[c.city, c.state].filter(Boolean).join(", ") || "—"}</p>
        </div>
      ),
    },
    {
      key: "status",
      header: "Account Status",
      render: (c) => <StatusBadge status={c.status} />,
    },
    {
      key: "kyc",
      header: "KYC Status",
      render: (c) => <StatusBadge status={c.kycStatus} />,
    },
    {
      key: "counts",
      header: "Policies / Claims",
      align: "right",
      render: (c) => (
        <span className="text-xs text-slate-700">
          {c.policyCount} / {c.claimCount}
        </span>
      ),
    },
    {
      key: "created",
      header: "Registered",
      render: (c) => <span className="text-xs text-slate-600">{formatDate(c.createdAt)}</span>,
    },
  ];

  return (
    <div className="space-y-6">
      <PageHeader
        title="Customer Management"
        description="Fictional policyholder directory, KYC verification status, and policy/claim history."
        actions={
          canWrite && (
            <Button onClick={() => setShowCreateForm((prev) => !prev)}>
              {showCreateForm ? <X className="h-4 w-4" /> : <Plus className="h-4 w-4" />}
              {showCreateForm ? "Close Form" : "Register Customer"}
            </Button>
          )
        }
      />

      {showCreateForm && canWrite && (
        <Card>
          <CardHeader>
            <CardTitle>Register New Policyholder (Fictional Demo Record)</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            {formError && <ErrorBanner message={formError} />}
            <form
              onSubmit={handleSubmit((values) => createMutation.mutate(values))}
              className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"
              noValidate
            >
              <div className="space-y-1">
                <Label htmlFor="cust-name">Full Name</Label>
                <Input id="cust-name" placeholder="Ananya Sharma" {...register("fullName")} />
                {errors.fullName && (
                  <p className="text-xs text-rose-600">{errors.fullName.message}</p>
                )}
              </div>
              <div className="space-y-1">
                <Label htmlFor="cust-email">Email Address</Label>
                <Input id="cust-email" type="email" placeholder="ananya@example.com" {...register("email")} />
                {errors.email && <p className="text-xs text-rose-600">{errors.email.message}</p>}
              </div>
              <div className="space-y-1">
                <Label htmlFor="cust-phone">Phone Number</Label>
                <Input id="cust-phone" placeholder="+91-9820011223" {...register("phone")} />
                {errors.phone && <p className="text-xs text-rose-600">{errors.phone.message}</p>}
              </div>
              <div className="space-y-1">
                <Label htmlFor="cust-address">Address Line</Label>
                <Input id="cust-address" placeholder="42 MG Road" {...register("addressLine")} />
              </div>
              <div className="space-y-1">
                <Label htmlFor="cust-city">City</Label>
                <Input id="cust-city" placeholder="Bengaluru" {...register("city")} />
              </div>
              <div className="space-y-1">
                <Label htmlFor="cust-state">State / Postal Code</Label>
                <div className="grid grid-cols-2 gap-2">
                  <Input id="cust-state" placeholder="Karnataka" {...register("state")} />
                  <Input aria-label="Postal Code" placeholder="560001" {...register("postalCode")} />
                </div>
              </div>
              <div className="flex justify-end sm:col-span-2 lg:col-span-3">
                <Button type="submit" disabled={isSubmitting || createMutation.isPending}>
                  {createMutation.isPending ? "Registering..." : "Save Customer"}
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
            aria-label="Search customers"
            placeholder="Search by customer code, name, email, or phone..."
            className="pl-9"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
          />
        </div>
        <select
          aria-label="Filter by customer status"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm text-slate-800"
          value={statusFilter}
          onChange={(e) => {
            setStatusFilter(e.target.value as CustomerStatus | "");
            setPage(1);
          }}
        >
          <option value="">All Statuses</option>
          <option value="Active">Active</option>
          <option value="Inactive">Inactive</option>
          <option value="Suspended">Suspended</option>
        </select>
        <select
          aria-label="Filter by KYC status"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm text-slate-800"
          value={kycFilter}
          onChange={(e) => {
            setKycFilter(e.target.value as KycStatus | "");
            setPage(1);
          }}
        >
          <option value="">All KYC</option>
          <option value="Pending">KYC Pending</option>
          <option value="Verified">KYC Verified</option>
          <option value="Rejected">KYC Rejected</option>
        </select>
      </div>

      {customersQuery.isError && (
        <ErrorBanner
          message={
            customersQuery.error instanceof Error
              ? customersQuery.error.message
              : "Failed to load customers."
          }
          onRetry={() => void customersQuery.refetch()}
        />
      )}

      <DataTable
        columns={columns}
        data={customersQuery.data?.items ?? []}
        rowKey={(c) => c.id}
        isLoading={customersQuery.isLoading}
        emptyTitle="No customers registered"
        emptyDescription="Register a customer or clear active filters to view policyholder records."
        page={customersQuery.data?.page}
        totalPages={customersQuery.data?.totalPages}
        onPageChange={setPage}
      />
    </div>
  );
}
