import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import {
  Activity,
  BarChart3,
  Briefcase,
  CheckCircle2,
  Clock,
  FileCheck2,
  FileSpreadsheet,
  FolderKanban,
  LifeBuoy,
  ShieldCheck,
  Users,
  XCircle,
} from "lucide-react";
import { Link } from "react-router-dom";
import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import { EmptyState, ErrorBanner, LoadingState } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { useAuth } from "@/features/auth/AuthContext";
import { apiRequest } from "@/lib/api";
import { formatCurrency, formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type {
  DashboardQueueItem,
  EmployeeDashboardData,
  ManagementDashboardData,
} from "./reportingTypes";

type DashboardViewMode = "management" | "employee";

function KpiCard({
  label,
  value,
  subtext,
  icon,
}: {
  label: string;
  value: string | number;
  subtext: string;
  icon: React.ReactNode;
}) {
  return (
    <Card>
      <CardContent className="pt-4">
        <div className="flex items-start justify-between gap-2">
          <div>
            <p className="text-xs font-medium uppercase tracking-wide text-slate-500">{label}</p>
            <p className="mt-1.5 text-2xl font-semibold text-slate-900">{value}</p>
            <p className="mt-1 text-xs text-slate-500">{subtext}</p>
          </div>
          <div className="rounded-md border border-slate-200 bg-slate-50 p-2 text-slate-700">
            {icon}
          </div>
        </div>
      </CardContent>
    </Card>
  );
}

function QueueListCard({
  title,
  emptyText,
  items,
  buildHref,
}: {
  title: string;
  emptyText: string;
  items: DashboardQueueItem[];
  buildHref: (id: number) => string;
}) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>{title}</CardTitle>
      </CardHeader>
      <CardContent>
        {items.length === 0 ? (
          <p className="text-xs text-slate-500">{emptyText}</p>
        ) : (
          <div className="divide-y divide-slate-100">
            {items.map((item) => (
              <div key={item.id} className="flex items-center justify-between gap-3 py-2.5">
                <div className="min-w-0">
                  <Link
                    to={buildHref(item.id)}
                    className="block truncate text-sm font-medium text-slate-900 hover:text-slate-700 hover:underline"
                  >
                    {item.referenceNumber} — {item.title}
                  </Link>
                  <p className="mt-0.5 text-xs text-slate-500">
                    Priority: {item.priority} • {formatDate(item.dateUtc)}
                  </p>
                </div>
                <StatusBadge status={item.status} />
              </div>
            ))}
          </div>
        )}
      </CardContent>
    </Card>
  );
}

export function DashboardPage() {
  const { user, hasPermission } = useAuth();
  const canViewManagement = hasPermission(Permissions.ReportsRead);
  const [selectedView, setSelectedView] = useState<DashboardViewMode | null>(null);

  const activeView: DashboardViewMode =
    selectedView ?? (canViewManagement ? "management" : "employee");

  const managementQuery = useQuery({
    queryKey: ["dashboard", "management"],
    queryFn: () => apiRequest<ManagementDashboardData>("/api/dashboard/management"),
    enabled: canViewManagement && activeView === "management",
  });

  const employeeQuery = useQuery({
    queryKey: ["dashboard", "employee", user?.id],
    queryFn: () => apiRequest<EmployeeDashboardData>("/api/dashboard/employee"),
    enabled: activeView === "employee",
  });

  return (
    <div className="space-y-6">
      <PageHeader
        title="Operations Dashboard"
        badgeText={activeView === "management" ? "Management MIS" : "Employee Workstation"}
        description={
          activeView === "management"
            ? "Live operational KPIs, claims throughput, and team workload metrics across ABC Assurance Services."
            : `Assigned operational queues, pending document reviews, and SLA alerts for ${user?.fullName ?? "Employee"}.`
        }
        actions={
          <div className="flex flex-wrap items-center gap-2">
            {canViewManagement && (
              <>
                <Button
                  type="button"
                  size="sm"
                  variant={activeView === "management" ? "primary" : "secondary"}
                  onClick={() => setSelectedView("management")}
                >
                  <BarChart3 className="h-3.5 w-3.5" />
                  Management View
                </Button>
                <Button
                  type="button"
                  size="sm"
                  variant={activeView === "employee" ? "primary" : "secondary"}
                  onClick={() => setSelectedView("employee")}
                >
                  <Briefcase className="h-3.5 w-3.5" />
                  My Workstation
                </Button>
                <Link
                  to="/reports"
                  className="inline-flex h-8 items-center gap-1.5 rounded-md border border-slate-300 bg-white px-3 text-xs font-medium text-slate-700 hover:bg-slate-50"
                >
                  <FileSpreadsheet className="h-3.5 w-3.5" />
                  MIS Reports
                </Link>
              </>
            )}
          </div>
        }
      />

      {activeView === "management" && canViewManagement && (
        <>
          {managementQuery.isLoading ? (
            <LoadingState message="Calculating live operational KPIs..." />
          ) : managementQuery.isError ? (
            <ErrorBanner
              message={
                managementQuery.error instanceof Error
                  ? managementQuery.error.message
                  : "Failed to load management dashboard metrics."
              }
              onRetry={() => void managementQuery.refetch()}
            />
          ) : managementQuery.data ? (
            <ManagementDashboardContent data={managementQuery.data} />
          ) : null}
        </>
      )}

      {activeView === "employee" && (
        <>
          {employeeQuery.isLoading ? (
            <LoadingState message="Loading your assigned operational queues..." />
          ) : employeeQuery.isError ? (
            <ErrorBanner
              message={
                employeeQuery.error instanceof Error
                  ? employeeQuery.error.message
                  : "Failed to load employee workstation queues."
              }
              onRetry={() => void employeeQuery.refetch()}
            />
          ) : employeeQuery.data ? (
            <EmployeeDashboardContent data={employeeQuery.data} />
          ) : null}
        </>
      )}
    </div>
  );
}

function ManagementDashboardContent({ data }: { data: ManagementDashboardData }) {
  return (
    <div className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <KpiCard
          label="Customers & Active Policies"
          value={data.totalCustomers}
          subtext={`${data.activePolicies} active insurance policies`}
          icon={<Users className="h-4 w-4" />}
        />
        <KpiCard
          label="Total & Pending Claims"
          value={data.totalClaims}
          subtext={`${data.pendingClaims} in active workflow`}
          icon={<FolderKanban className="h-4 w-4" />}
        />
        <KpiCard
          label="Decisions (Approved / Rejected)"
          value={`${data.approvedClaims} / ${data.rejectedClaims}`}
          subtext={`Claimed ${formatCurrency(data.totalClaimedAmount)} • Approved ${formatCurrency(data.totalApprovedAmount)}`}
          icon={<CheckCircle2 className="h-4 w-4" />}
        />
        <KpiCard
          label="Verification & Cycle Time"
          value={`${data.averageProcessingHours} hrs`}
          subtext={`${data.pendingDocuments} documents awaiting verification`}
          icon={<Clock className="h-4 w-4" />}
        />
      </div>

      <div className="grid gap-4 lg:grid-cols-2">
        <Card>
          <CardHeader>
            <CardTitle>Claims Pipeline by Status</CardTitle>
          </CardHeader>
          <CardContent>
            {data.claimsByStatus.length === 0 ? (
              <EmptyState
                title="No claims recorded"
                description="Register claims to visualize status distribution."
              />
            ) : (
              <div className="h-64 w-full">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={data.claimsByStatus}>
                    <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" />
                    <XAxis dataKey="label" tick={{ fontSize: 11 }} />
                    <YAxis allowDecimals={false} tick={{ fontSize: 11 }} />
                    <Tooltip />
                    <Bar dataKey="count" name="Claims" fill="#0f172a" radius={[4, 4, 0, 0]} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            )}
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Monthly Claim Throughput</CardTitle>
          </CardHeader>
          <CardContent>
            {data.monthlyTrends.length === 0 ? (
              <EmptyState
                title="No monthly trend data"
                description="Monthly claim submissions and decisions will appear here."
              />
            ) : (
              <div className="h-64 w-full">
                <ResponsiveContainer width="100%" height="100%">
                  <LineChart data={data.monthlyTrends}>
                    <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" />
                    <XAxis dataKey="month" tick={{ fontSize: 11 }} />
                    <YAxis allowDecimals={false} tick={{ fontSize: 11 }} />
                    <Tooltip />
                    <Legend />
                    <Line
                      type="monotone"
                      dataKey="submittedCount"
                      name="Submitted"
                      stroke="#0f172a"
                      strokeWidth={2}
                    />
                    <Line
                      type="monotone"
                      dataKey="approvedCount"
                      name="Approved"
                      stroke="#059669"
                      strokeWidth={2}
                    />
                    <Line
                      type="monotone"
                      dataKey="rejectedCount"
                      name="Rejected"
                      stroke="#dc2626"
                      strokeWidth={2}
                    />
                  </LineChart>
                </ResponsiveContainer>
              </div>
            )}
          </CardContent>
        </Card>
      </div>

      <div className="grid gap-4 lg:grid-cols-2">
        <Card>
          <CardHeader>
            <CardTitle>Claims Exposure by Policy Category</CardTitle>
          </CardHeader>
          <CardContent>
            {data.claimsByCategory.length === 0 ? (
              <p className="text-xs text-slate-500">No policy category data available.</p>
            ) : (
              <div className="space-y-3">
                {data.claimsByCategory.map((item) => (
                  <div
                    key={item.label}
                    className="flex items-center justify-between rounded-md border border-slate-200 px-3 py-2 text-sm"
                  >
                    <div className="flex items-center gap-2">
                      <ShieldCheck className="h-4 w-4 text-slate-600" />
                      <span className="font-medium text-slate-900">{item.label}</span>
                    </div>
                    <div className="text-right text-xs text-slate-600">
                      <span className="font-semibold text-slate-900">{item.count} claims</span>
                      <span className="mx-1.5">•</span>
                      <span>{formatCurrency(item.amount)}</span>
                    </div>
                  </div>
                ))}
              </div>
            )}
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Employee Operational Workload</CardTitle>
          </CardHeader>
          <CardContent>
            {data.topEmployeeWorkloads.length === 0 ? (
              <p className="text-xs text-slate-500">No active employee assignments recorded.</p>
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-xs">
                  <thead>
                    <tr className="border-b border-slate-200 text-slate-500">
                      <th className="py-2 font-medium">Employee</th>
                      <th className="py-2 font-medium">Claims</th>
                      <th className="py-2 font-medium">Open Cases</th>
                      <th className="py-2 font-medium">Escalated</th>
                      <th className="py-2 font-medium">Overdue</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {data.topEmployeeWorkloads.map((emp) => (
                      <tr key={emp.userId}>
                        <td className="py-2">
                          <div className="font-medium text-slate-900">{emp.fullName}</div>
                          <div className="text-[11px] text-slate-500">
                            {emp.employeeCode} • {emp.jobTitle}
                          </div>
                        </td>
                        <td className="py-2 font-medium text-slate-900">{emp.activeClaims}</td>
                        <td className="py-2 text-slate-700">{emp.openCases}</td>
                        <td className="py-2">
                          <Badge variant={emp.escalatedCases > 0 ? "warning" : "default"}>
                            {emp.escalatedCases}
                          </Badge>
                        </td>
                        <td className="py-2">
                          <Badge variant={emp.overdueCases > 0 ? "danger" : "default"}>
                            {emp.overdueCases}
                          </Badge>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </CardContent>
        </Card>
      </div>
    </div>
  );
}

function EmployeeDashboardContent({ data }: { data: EmployeeDashboardData }) {
  return (
    <div className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-5">
        <KpiCard
          label="Assigned Claims"
          value={data.assignedClaimsCount}
          subtext="Active claims in your queue"
          icon={<FolderKanban className="h-4 w-4" />}
        />
        <KpiCard
          label="Open Cases"
          value={data.openCasesCount}
          subtext="Operational cases assigned"
          icon={<Briefcase className="h-4 w-4" />}
        />
        <KpiCard
          label="Overdue Cases"
          value={data.overdueCasesCount}
          subtext="Requires immediate attention"
          icon={<XCircle className="h-4 w-4" />}
        />
        <KpiCard
          label="Pending Documents"
          value={data.documentsAwaitingVerificationCount}
          subtext="Verification tasks in queue"
          icon={<FileCheck2 className="h-4 w-4" />}
        />
        <KpiCard
          label="Open Support Tickets"
          value={data.openSupportTicketsCount}
          subtext="Customer support items"
          icon={<LifeBuoy className="h-4 w-4" />}
        />
      </div>

      <div className="grid gap-4 lg:grid-cols-3">
        <QueueListCard
          title="My Assigned Claims"
          emptyText="No active claims currently assigned to you."
          items={data.assignedClaims}
          buildHref={(id) => `/claims/${id}`}
        />
        <QueueListCard
          title="Cases Requiring Attention"
          emptyText="No open operational cases assigned to you."
          items={data.attentionCases}
          buildHref={(id) => `/cases/${id}`}
        />
        <QueueListCard
          title="Documents Awaiting Verification"
          emptyText="No verification documents assigned or queued."
          items={data.pendingDocuments}
          buildHref={(id) => `/documents/${id}`}
        />
      </div>

      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            <Activity className="h-4 w-4 text-slate-600" />
            Recent Operational Activity
          </CardTitle>
        </CardHeader>
        <CardContent>
          {data.recentActivities.length === 0 ? (
            <p className="text-xs text-slate-500">No recent user audit activity recorded yet.</p>
          ) : (
            <div className="divide-y divide-slate-100">
              {data.recentActivities.map((act) => (
                <div key={act.id} className="flex items-center justify-between py-2 text-xs">
                  <div>
                    <span className="font-semibold text-slate-900">{act.action}</span>
                    <span className="mx-1.5 text-slate-400">•</span>
                    <span className="text-slate-600">
                      {act.entityType} #{act.entityId}
                    </span>
                  </div>
                  <span className="text-slate-500">{formatDate(act.occurredAt)}</span>
                </div>
              ))}
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
