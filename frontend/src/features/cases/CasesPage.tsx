import { zodResolver } from "@hookform/resolvers/zod";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, Plus, Search, Users, X } from "lucide-react";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { Link, useSearchParams } from "react-router-dom";
import { z } from "zod";
import { DataTable, type DataColumn } from "@/components/shared/DataTable";
import { ErrorBanner } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input, Label } from "@/components/ui/input";
import { useAuth } from "@/features/auth/AuthContext";
import type { AssigneeOption, ClaimListItem } from "@/features/claims/claimTypes";
import type { PagedResult } from "@/features/customers/customerTypes";
import { apiRequest } from "@/lib/api";
import { formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type {
  CaseDetail,
  CaseListItem,
  CasePriority,
  CaseStatus,
  EmployeeWorkloadItem,
} from "./caseTypes";

const createCaseSchema = z.object({
  claimId: z.string().optional(),
  title: z.string().min(3, "Case title is required.").max(200),
  category: z.string().min(2, "Category is required.").max(80),
  priority: z.enum(["Low", "Medium", "High", "Critical"]),
  assignedToUserId: z.string().optional(),
  dueDate: z.string().optional(),
  description: z.string().max(2000).optional(),
});

type CreateCaseForm = z.infer<typeof createCaseSchema>;

export function CasesPage() {
  const { user, hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const [searchParams] = useSearchParams();
  const canWrite = hasPermission(Permissions.CasesWrite);

  const initialClaimId = searchParams.get("claimId") ?? "";

  const [search, setSearch] = useState("");
  const [statusFilter, setStatusFilter] = useState<CaseStatus | "">("");
  const [priorityFilter, setPriorityFilter] = useState<CasePriority | "">("");
  const [assignedToMe, setAssignedToMe] = useState(false);
  const [overdueOnly, setOverdueOnly] = useState(false);
  const [showWorkload, setShowWorkload] = useState(false);
  const [showCreate, setShowCreate] = useState(Boolean(initialClaimId));
  const [page, setPage] = useState(1);
  const [formError, setFormError] = useState<string | null>(null);

  const queryParams = new URLSearchParams({
    page: String(page),
    pageSize: "10",
  });
  if (search.trim()) queryParams.set("search", search.trim());
  if (statusFilter) queryParams.set("status", statusFilter);
  if (priorityFilter) queryParams.set("priority", priorityFilter);
  if (assignedToMe && user) queryParams.set("assignedToUserId", String(user.id));
  if (initialClaimId) queryParams.set("claimId", initialClaimId);
  if (overdueOnly) queryParams.set("overdueOnly", "true");

  const casesQuery = useQuery({
    queryKey: ["cases", search, statusFilter, priorityFilter, assignedToMe, overdueOnly, initialClaimId, page],
    queryFn: () => apiRequest<PagedResult<CaseListItem>>(`/api/cases?${queryParams}`),
  });

  const workloadQuery = useQuery({
    queryKey: ["cases-workload"],
    queryFn: () => apiRequest<EmployeeWorkloadItem[]>("/api/cases/workload"),
    enabled: showWorkload,
  });

  const assigneesQuery = useQuery({
    queryKey: ["cases-assignees"],
    queryFn: () => apiRequest<AssigneeOption[]>("/api/cases/assignees"),
    enabled: showCreate && canWrite,
  });

  const claimsQuery = useQuery({
    queryKey: ["cases-claims-dropdown"],
    queryFn: () => apiRequest<PagedResult<ClaimListItem>>("/api/claims?page=1&pageSize=100"),
    enabled: showCreate && canWrite,
  });

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<CreateCaseForm>({
    resolver: zodResolver(createCaseSchema),
    defaultValues: {
      claimId: initialClaimId,
      category: "Document Follow-up",
      priority: "Medium",
    },
  });

  const createMutation = useMutation({
    mutationFn: (values: CreateCaseForm) =>
      apiRequest<CaseDetail>("/api/cases", {
        method: "POST",
        body: JSON.stringify({
          claimId: values.claimId ? Number(values.claimId) : null,
          customerId: null,
          title: values.title,
          description: values.description || null,
          category: values.category,
          priority: values.priority,
          assignedToUserId: values.assignedToUserId ? Number(values.assignedToUserId) : null,
          dueDate: values.dueDate ? new Date(values.dueDate).toISOString() : null,
        }),
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["cases"] });
      await queryClient.invalidateQueries({ queryKey: ["cases-workload"] });
      reset();
      setFormError(null);
      setShowCreate(false);
    },
    onError: (err) => {
      setFormError(err instanceof Error ? err.message : "Failed to create case.");
    },
  });

  const columns: DataColumn<CaseListItem>[] = [
    {
      key: "caseNumber",
      header: "Case Ref",
      render: (c) => (
        <Link
          to={`/cases/${c.id}`}
          className="font-mono text-xs font-semibold text-blue-700 hover:underline"
        >
          {c.caseNumber}
        </Link>
      ),
    },
    {
      key: "title",
      header: "Case & Category",
      render: (c) => (
        <div>
          <p className="font-medium text-slate-900">{c.title}</p>
          <p className="text-xs text-slate-500">
            {c.category}
            {c.claimNumber ? ` • ${c.claimNumber}` : ""}
          </p>
        </div>
      ),
    },
    {
      key: "priority",
      header: "Priority",
      render: (c) => <StatusBadge status={c.priority} />,
    },
    {
      key: "status",
      header: "Status",
      render: (c) => (
        <div className="flex items-center gap-1.5">
          <StatusBadge status={c.status} />
          {c.isOverdue && (
            <Badge variant="danger">
              <AlertTriangle className="mr-1 h-3 w-3" />
              Overdue
            </Badge>
          )}
        </div>
      ),
    },
    {
      key: "assignee",
      header: "Assigned To",
      render: (c) => (
        <span className="text-xs text-slate-700">{c.assignedToName || "Unassigned"}</span>
      ),
    },
    {
      key: "dueDate",
      header: "Due Date",
      render: (c) => <span className="text-xs text-slate-600">{formatDate(c.dueDate)}</span>,
    },
  ];

  const workloadColumns: DataColumn<EmployeeWorkloadItem>[] = [
    {
      key: "emp",
      header: "Employee",
      render: (w) => (
        <div>
          <p className="font-medium text-slate-900">{w.fullName}</p>
          <p className="text-xs text-slate-500">
            {w.employeeCode} • {w.jobTitle}
          </p>
        </div>
      ),
    },
    { key: "open", header: "Open Cases", align: "right", render: (w) => w.openCases },
    { key: "escalated", header: "Escalated", align: "right", render: (w) => w.escalatedCases },
    { key: "overdue", header: "Overdue", align: "right", render: (w) => w.overdueCases },
    { key: "claims", header: "Active Claims", align: "right", render: (w) => w.activeClaims },
  ];

  return (
    <div className="space-y-6">
      <PageHeader
        title="Operational Case Management"
        description="Assign back-office tasks, manage SLA due dates, record internal notes, and handle escalations."
        actions={
          <div className="flex items-center gap-2">
            <Button variant="secondary" onClick={() => setShowWorkload((prev) => !prev)}>
              <Users className="h-4 w-4" />
              {showWorkload ? "Hide Workload" : "Employee Workload"}
            </Button>
            {canWrite && (
              <Button onClick={() => setShowCreate((prev) => !prev)}>
                {showCreate ? <X className="h-4 w-4" /> : <Plus className="h-4 w-4" />}
                {showCreate ? "Close Form" : "Create Case"}
              </Button>
            )}
          </div>
        }
      />

      {showWorkload && (
        <div className="space-y-2">
          <h2 className="text-sm font-semibold text-slate-900">
            Live Employee Workload Distribution
          </h2>
          {workloadQuery.isError && <ErrorBanner message="Failed to load employee workload." />}
          <DataTable
            columns={workloadColumns}
            data={workloadQuery.data ?? []}
            rowKey={(w) => w.userId}
            isLoading={workloadQuery.isLoading}
          />
        </div>
      )}

      {showCreate && canWrite && (
        <Card>
          <CardHeader>
            <CardTitle>Create Operational Case</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            {formError && <ErrorBanner message={formError} />}
            <form
              onSubmit={handleSubmit((values) => createMutation.mutate(values))}
              className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"
              noValidate
            >
              <div className="space-y-1 sm:col-span-2">
                <Label htmlFor="case-title">Case Title</Label>
                <Input
                  id="case-title"
                  placeholder="Verify hospital discharge summary discrepancy"
                  {...register("title")}
                />
                {errors.title && <p className="text-xs text-rose-600">{errors.title.message}</p>}
              </div>

              <div className="space-y-1">
                <Label htmlFor="case-category">Category</Label>
                <Input id="case-category" {...register("category")} />
                {errors.category && (
                  <p className="text-xs text-rose-600">{errors.category.message}</p>
                )}
              </div>

              <div className="space-y-1">
                <Label htmlFor="case-claim">Linked Claim (Optional)</Label>
                <select
                  id="case-claim"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  {...register("claimId")}
                >
                  <option value="">General Back-Office Task</option>
                  {(claimsQuery.data?.items ?? []).map((cl) => (
                    <option key={cl.id} value={cl.id}>
                      {cl.claimNumber} — {cl.title}
                    </option>
                  ))}
                </select>
              </div>

              <div className="space-y-1">
                <Label htmlFor="case-priority">Priority</Label>
                <select
                  id="case-priority"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  {...register("priority")}
                >
                  <option value="Low">Low</option>
                  <option value="Medium">Medium</option>
                  <option value="High">High</option>
                  <option value="Critical">Critical</option>
                </select>
              </div>

              <div className="grid grid-cols-2 gap-2">
                <div className="space-y-1">
                  <Label htmlFor="case-assignee">Assignee</Label>
                  <select
                    id="case-assignee"
                    className="h-9 w-full rounded-md border border-slate-300 bg-white px-2 text-sm"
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
                <div className="space-y-1">
                  <Label htmlFor="case-due">Due Date</Label>
                  <Input id="case-due" type="date" {...register("dueDate")} />
                </div>
              </div>

              <div className="space-y-1 sm:col-span-2 lg:col-span-3">
                <Label htmlFor="case-desc">Case Instructions / Notes</Label>
                <textarea
                  id="case-desc"
                  rows={2}
                  className="w-full rounded-md border border-slate-300 bg-white px-3 py-2 text-sm"
                  {...register("description")}
                />
              </div>

              <div className="flex justify-end sm:col-span-2 lg:col-span-3">
                <Button type="submit" disabled={isSubmitting || createMutation.isPending}>
                  {createMutation.isPending ? "Creating..." : "Create Operational Case"}
                </Button>
              </div>
            </form>
          </CardContent>
        </Card>
      )}

      {/* Filters */}
      <div className="flex flex-col gap-3 rounded-md border border-slate-200 bg-white p-3 sm:flex-row sm:items-center">
        <div className="relative flex-1">
          <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
          <Input
            aria-label="Search operational cases"
            placeholder="Search by case number, title, category, or claim..."
            className="pl-9"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
          />
        </div>
        <select
          aria-label="Filter by case status"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm"
          value={statusFilter}
          onChange={(e) => {
            setStatusFilter(e.target.value as CaseStatus | "");
            setPage(1);
          }}
        >
          <option value="">All Statuses</option>
          <option value="Open">Open</option>
          <option value="InProgress">In Progress</option>
          <option value="Escalated">Escalated</option>
          <option value="OnHold">On Hold</option>
          <option value="Resolved">Resolved</option>
          <option value="Closed">Closed</option>
        </select>
        <select
          aria-label="Filter by case priority"
          className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm"
          value={priorityFilter}
          onChange={(e) => {
            setPriorityFilter(e.target.value as CasePriority | "");
            setPage(1);
          }}
        >
          <option value="">All Priorities</option>
          <option value="Low">Low</option>
          <option value="Medium">Medium</option>
          <option value="High">High</option>
          <option value="Critical">Critical</option>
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
        <label className="inline-flex items-center gap-1.5 text-xs font-medium text-rose-700 whitespace-nowrap">
          <input
            type="checkbox"
            checked={overdueOnly}
            onChange={(e) => {
              setOverdueOnly(e.target.checked);
              setPage(1);
            }}
          />
          Overdue
        </label>
      </div>

      {casesQuery.isError && (
        <ErrorBanner
          message={casesQuery.error instanceof Error ? casesQuery.error.message : "Failed to load cases."}
          onRetry={() => void casesQuery.refetch()}
        />
      )}

      <DataTable
        columns={columns}
        data={casesQuery.data?.items ?? []}
        rowKey={(c) => c.id}
        isLoading={casesQuery.isLoading}
        emptyTitle="No operational cases"
        emptyDescription="Create a case or clear active filters to view tasks."
        page={casesQuery.data?.page}
        totalPages={casesQuery.data?.totalPages}
        onPageChange={setPage}
      />
    </div>
  );
}
