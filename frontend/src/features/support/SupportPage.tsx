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
import type { AssigneeOption, ClaimListItem } from "@/features/claims/claimTypes";
import type { CustomerListItem, PagedResult } from "@/features/customers/customerTypes";
import { apiRequest } from "@/lib/api";
import { formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type {
  SupportTicketDetail,
  SupportTicketListItem,
  TicketCategory,
  TicketPriority,
  TicketStatus,
} from "./supportTypes";

const createTicketSchema = z.object({
  customerId: z.coerce.number().int().positive("Select a customer."),
  claimId: z.string().optional(),
  category: z.enum([
    "ClaimInquiry",
    "PolicyUpdate",
    "DocumentHelp",
    "Billing",
    "Complaint",
    "General",
  ]),
  priority: z.enum(["Low", "Medium", "High", "Urgent"]),
  subject: z.string().min(3, "Subject is required.").max(200),
  description: z.string().min(5, "Description is required.").max(2000),
  assignedToUserId: z.string().optional(),
});

type CreateTicketForm = z.infer<typeof createTicketSchema>;

export function SupportPage() {
  const { user, hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canWrite = hasPermission(Permissions.SupportWrite);

  const [search, setSearch] = useState("");
  const [categoryFilter, setCategoryFilter] = useState<TicketCategory | "">("");
  const [statusFilter, setStatusFilter] = useState<TicketStatus | "">("");
  const [priorityFilter, setPriorityFilter] = useState<TicketPriority | "">("");
  const [assignedToMe, setAssignedToMe] = useState(false);
  const [page, setPage] = useState(1);
  const [showCreate, setShowCreate] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);

  const queryParams = new URLSearchParams({ page: String(page), pageSize: "10" });
  if (search.trim()) queryParams.set("search", search.trim());
  if (categoryFilter) queryParams.set("category", categoryFilter);
  if (statusFilter) queryParams.set("status", statusFilter);
  if (priorityFilter) queryParams.set("priority", priorityFilter);
  if (assignedToMe && user) queryParams.set("assignedToUserId", String(user.id));

  const ticketsQuery = useQuery({
    queryKey: ["support-tickets", search, categoryFilter, statusFilter, priorityFilter, assignedToMe, page],
    queryFn: () =>
      apiRequest<PagedResult<SupportTicketListItem>>(`/api/support/tickets?${queryParams}`),
  });

  const {
    register,
    handleSubmit,
    watch,
    reset,
    setValue,
    formState: { errors, isSubmitting },
  } = useForm<CreateTicketForm>({
    resolver: zodResolver(createTicketSchema),
    defaultValues: {
      category: "ClaimInquiry",
      priority: "Medium",
    },
  });

  const selectedCustomerId = watch("customerId");

  const customersQuery = useQuery({
    queryKey: ["support-form-customers"],
    queryFn: () => apiRequest<PagedResult<CustomerListItem>>("/api/customers?page=1&pageSize=100"),
    enabled: showCreate && canWrite,
  });

  const claimsQuery = useQuery({
    queryKey: ["support-form-claims", selectedCustomerId],
    queryFn: () =>
      apiRequest<PagedResult<ClaimListItem>>(
        `/api/claims?customerId=${selectedCustomerId}&page=1&pageSize=100`
      ),
    enabled: showCreate && canWrite && Number(selectedCustomerId) > 0,
  });

  const assigneesQuery = useQuery({
    queryKey: ["support-assignees"],
    queryFn: () => apiRequest<AssigneeOption[]>("/api/support/assignees"),
    enabled: showCreate && canWrite,
  });

  const createMutation = useMutation({
    mutationFn: (values: CreateTicketForm) =>
      apiRequest<SupportTicketDetail>("/api/support/tickets", {
        method: "POST",
        body: JSON.stringify({
          customerId: values.customerId,
          claimId: values.claimId ? Number(values.claimId) : null,
          category: values.category,
          priority: values.priority,
          subject: values.subject,
          description: values.description,
          assignedToUserId: values.assignedToUserId ? Number(values.assignedToUserId) : null,
        }),
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["support-tickets"] });
      reset();
      setFormError(null);
      setShowCreate(false);
    },
    onError: (err) => setFormError(err instanceof Error ? err.message : "Failed to create ticket."),
  });

  const columns: DataColumn<SupportTicketListItem>[] = [
    {
      key: "ticketNumber",
      header: "Ticket Ref",
      render: (t) => (
        <Link
          to={`/support/${t.id}`}
          className="font-mono text-xs font-semibold text-blue-700 hover:underline"
        >
          {t.ticketNumber}
        </Link>
      ),
    },
    {
      key: "subject",
      header: "Subject & Category",
      render: (t) => (
        <div>
          <p className="font-medium text-slate-900">{t.subject}</p>
          <p className="text-xs text-slate-500">
            {t.category}
            {t.claimNumber ? ` • ${t.claimNumber}` : ""}
          </p>
        </div>
      ),
    },
    {
      key: "customer",
      header: "Customer",
      render: (t) => (
        <div>
          <p className="text-sm text-slate-800">{t.customerName}</p>
          <p className="font-mono text-[11px] text-slate-500">{t.customerCode}</p>
        </div>
      ),
    },
    {
      key: "priority",
      header: "Priority",
      render: (t) => <StatusBadge status={t.priority} />,
    },
    {
      key: "status",
      header: "Status",
      render: (t) => <StatusBadge status={t.status} />,
    },
    {
      key: "assignee",
      header: "Assigned To",
      render: (t) => (
        <span className="text-xs text-slate-700">{t.assignedToName || "Unassigned"}</span>
      ),
    },
    {
      key: "createdAt",
      header: "Created",
      render: (t) => <span className="text-xs text-slate-600">{formatDate(t.createdAt)}</span>,
    },
  ];

  return (
    <div className="space-y-6">
      <PageHeader
        title="Customer Support Desk"
        description="Log policyholder inquiries, manage resolution SLAs, and separate internal staff notes from customer responses."
        actions={
          canWrite && (
            <Button onClick={() => setShowCreate((prev) => !prev)}>
              {showCreate ? <X className="h-4 w-4" /> : <Plus className="h-4 w-4" />}
              {showCreate ? "Close Form" : "New Support Ticket"}
            </Button>
          )
        }
      />

      {showCreate && canWrite && (
        <Card>
          <CardHeader>
            <CardTitle>Create Support Ticket</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            {formError && <ErrorBanner message={formError} />}
            <form
              onSubmit={handleSubmit((values) => createMutation.mutate(values))}
              className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"
              noValidate
            >
              <div className="space-y-1">
                <Label htmlFor="tkt-customer">Customer</Label>
                <select
                  id="tkt-customer"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  {...register("customerId", { onChange: () => setValue("claimId", "") })}
                >
                  <option value="">Select customer...</option>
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
                <Label htmlFor="tkt-claim">Related Claim (Optional)</Label>
                <select
                  id="tkt-claim"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  disabled={!selectedCustomerId}
                  {...register("claimId")}
                >
                  <option value="">General Policyholder Inquiry</option>
                  {(claimsQuery.data?.items ?? []).map((cl) => (
                    <option key={cl.id} value={cl.id}>
                      {cl.claimNumber} — {cl.title}
                    </option>
                  ))}
                </select>
              </div>

              <div className="grid grid-cols-2 gap-2">
                <div className="space-y-1">
                  <Label htmlFor="tkt-cat">Category</Label>
                  <select
                    id="tkt-cat"
                    className="h-9 w-full rounded-md border border-slate-300 bg-white px-2 text-sm"
                    {...register("category")}
                  >
                    <option value="ClaimInquiry">Claim Inquiry</option>
                    <option value="PolicyUpdate">Policy Update</option>
                    <option value="DocumentHelp">Document Help</option>
                    <option value="Billing">Billing</option>
                    <option value="Complaint">Complaint</option>
                    <option value="General">General</option>
                  </select>
                </div>
                <div className="space-y-1">
                  <Label htmlFor="tkt-prio">Priority</Label>
                  <select
                    id="tkt-prio"
                    className="h-9 w-full rounded-md border border-slate-300 bg-white px-2 text-sm"
                    {...register("priority")}
                  >
                    <option value="Low">Low</option>
                    <option value="Medium">Medium</option>
                    <option value="High">High</option>
                    <option value="Urgent">Urgent</option>
                  </select>
                </div>
              </div>

              <div className="space-y-1 sm:col-span-2">
                <Label htmlFor="tkt-subject">Subject</Label>
                <Input
                  id="tkt-subject"
                  placeholder="Requesting status update on reimbursement claim"
                  {...register("subject")}
                />
                {errors.subject && (
                  <p className="text-xs text-rose-600">{errors.subject.message}</p>
                )}
              </div>

              <div className="space-y-1">
                <Label htmlFor="tkt-assignee">Assign To</Label>
                <select
                  id="tkt-assignee"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  {...register("assignedToUserId")}
                >
                  <option value="">Unassigned</option>
                  {(assigneesQuery.data ?? []).map((emp) => (
                    <option key={emp.id} value={emp.id}>
                      {emp.fullName}
                    </option>
                  ))}
                </select>
              </div>

              <div className="space-y-1 sm:col-span-2 lg:col-span-3">
                <Label htmlFor="tkt-desc">Description</Label>
                <textarea
                  id="tkt-desc"
                  rows={2}
                  className="w-full rounded-md border border-slate-300 px-3 py-2 text-sm"
                  {...register("description")}
                />
                {errors.description && (
                  <p className="text-xs text-rose-600">{errors.description.message}</p>
                )}
              </div>

              <div className="flex justify-end sm:col-span-2 lg:col-span-3">
                <Button type="submit" disabled={isSubmitting || createMutation.isPending}>
                  {createMutation.isPending ? "Creating..." : "Create Ticket"}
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
            aria-label="Search support tickets"
            placeholder="Search by ticket ref, subject, customer, or claim..."
            className="pl-9"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
          />
        </div>
        <select
          aria-label="Filter by ticket category"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm"
          value={categoryFilter}
          onChange={(e) => {
            setCategoryFilter(e.target.value as TicketCategory | "");
            setPage(1);
          }}
        >
          <option value="">All Categories</option>
          <option value="ClaimInquiry">Claim Inquiry</option>
          <option value="PolicyUpdate">Policy Update</option>
          <option value="DocumentHelp">Document Help</option>
          <option value="Billing">Billing</option>
          <option value="Complaint">Complaint</option>
          <option value="General">General</option>
        </select>
        <select
          aria-label="Filter by ticket priority"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm"
          value={priorityFilter}
          onChange={(e) => {
            setPriorityFilter(e.target.value as TicketPriority | "");
            setPage(1);
          }}
        >
          <option value="">All Priorities</option>
          <option value="Low">Low</option>
          <option value="Medium">Medium</option>
          <option value="High">High</option>
          <option value="Urgent">Urgent</option>
        </select>
        <select
          aria-label="Filter by ticket status"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm"
          value={statusFilter}
          onChange={(e) => {
            setStatusFilter(e.target.value as TicketStatus | "");
            setPage(1);
          }}
        >
          <option value="">All Statuses</option>
          <option value="New">New</option>
          <option value="Assigned">Assigned</option>
          <option value="InProgress">In Progress</option>
          <option value="WaitingOnCustomer">Waiting On Customer</option>
          <option value="Resolved">Resolved</option>
          <option value="Closed">Closed</option>
        </select>
        <label className="inline-flex items-center gap-1.5 text-xs font-medium text-slate-700 whitespace-nowrap">
          <input
            type="checkbox"
            checked={assignedToMe}
            onChange={(e) => {
              setAssignedToMe(e.target.checked);
              setPage(1);
            }}
          />
          Mine
        </label>
      </div>

      {ticketsQuery.isError && (
        <ErrorBanner
          message={
            ticketsQuery.error instanceof Error
              ? ticketsQuery.error.message
              : "Failed to load support tickets."
          }
          onRetry={() => void ticketsQuery.refetch()}
        />
      )}

      <DataTable
        columns={columns}
        data={ticketsQuery.data?.items ?? []}
        rowKey={(t) => t.id}
        isLoading={ticketsQuery.isLoading}
        emptyTitle="No support tickets found"
        emptyDescription="Create a customer support ticket or adjust active filters."
        page={ticketsQuery.data?.page}
        totalPages={ticketsQuery.data?.totalPages}
        onPageChange={setPage}
      />
    </div>
  );
}
