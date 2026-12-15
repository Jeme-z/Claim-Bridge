import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router-dom";
import { ErrorBanner, LoadingState } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Badge } from "@/components/ui/badge";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { useAuth } from "@/features/auth/AuthContext";
import { fetchSystemHealth } from "@/lib/api";

export function WorkspaceOverviewPage() {
  const { user } = useAuth();
  const healthQuery = useQuery({
    queryKey: ["system-health"],
    queryFn: fetchSystemHealth,
    retry: false,
  });

  return (
    <div className="space-y-6">
      <PageHeader
        title={`Welcome, ${user?.fullName ?? "Employee"}`}
        description="Operational workstation for ABC Assurance Services Pvt. Ltd."
        badgeText={user?.roles[0] ?? "Authenticated"}
      />

      <div className="grid gap-4 md:grid-cols-3">
        <Card>
          <CardHeader>
            <CardTitle>Employee Identity</CardTitle>
          </CardHeader>
          <CardContent className="space-y-1.5 text-xs text-slate-600">
            <p>
              <span className="font-semibold text-slate-900">Employee Code:</span>{" "}
              {user?.employeeCode}
            </p>
            <p>
              <span className="font-semibold text-slate-900">Job Title:</span> {user?.jobTitle}
            </p>
            <p>
              <span className="font-semibold text-slate-900">Department:</span>{" "}
              {user?.departmentName ?? "Unassigned"}
            </p>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Assigned Permissions</CardTitle>
          </CardHeader>
          <CardContent className="space-y-2">
            <p className="text-xs text-slate-600">
              Active permissions enforced on backend endpoints:
            </p>
            <div className="flex flex-wrap gap-1.5">
              {(user?.permissions ?? []).slice(0, 6).map((perm) => (
                <Badge key={perm} variant="default">
                  {perm}
                </Badge>
              ))}
              {(user?.permissions.length ?? 0) > 6 && (
                <Badge variant="info">+{(user?.permissions.length ?? 0) - 6} more</Badge>
              )}
            </div>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Platform Readiness</CardTitle>
          </CardHeader>
          <CardContent className="space-y-2">
            {healthQuery.isLoading && <LoadingState message="Checking API health..." />}
            {healthQuery.isError && (
              <ErrorBanner message="Unable to fetch system health." />
            )}
            {healthQuery.data && (
              <div className="space-y-1.5 text-xs text-slate-600">
                <div className="flex items-center gap-2">
                  <span className="font-semibold text-slate-900">API:</span>
                  <StatusBadge status={healthQuery.data.status} />
                  <span className="font-semibold text-slate-900">DB:</span>
                  <StatusBadge status={healthQuery.data.databaseStatus} />
                </div>
                <p>
                  Dashboard KPI charts and queues activate in Phase 12 once operational modules are populated with real SQL Server records.
                </p>
                <Link to="/account" className="inline-block font-medium text-blue-700 hover:underline">
                  Manage active JWT sessions →
                </Link>
              </div>
            )}
          </CardContent>
        </Card>
      </div>
    </div>
  );
}
