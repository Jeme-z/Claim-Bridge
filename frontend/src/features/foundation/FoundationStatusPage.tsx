import { useQuery } from "@tanstack/react-query";
import { Activity, AlertCircle, Building2, CheckCircle2, Database, RefreshCw, ShieldCheck } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { fetchSystemHealth } from "@/lib/api";

export function FoundationStatusPage() {
  const { data, isLoading, isError, error, refetch, isFetching } = useQuery({
    queryKey: ["system-health"],
    queryFn: fetchSystemHealth,
    retry: false,
  });

  return (
    <div className="min-h-screen bg-slate-50 text-slate-900">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl items-center justify-between px-6 py-4">
          <div className="flex items-center gap-3">
            <div className="flex h-9 w-9 items-center justify-center rounded-md bg-slate-900 text-white">
              <Building2 className="h-5 w-5" />
            </div>
            <div>
              <h1 className="text-base font-semibold tracking-tight text-slate-900">
                ClaimBridge Operations Platform
              </h1>
              <p className="text-xs text-slate-500">
                ABC Assurance Services Pvt. Ltd. — Phase 1 Foundation
              </p>
            </div>
          </div>
          <Badge variant="info">Phase 1: Foundation</Badge>
        </div>
      </header>

      <main className="mx-auto max-w-6xl space-y-6 px-6 py-8">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="text-lg font-semibold text-slate-900">
              Platform Connectivity &amp; Readiness
            </h2>
            <p className="text-sm text-slate-600">
              Live status retrieved from the ASP.NET Core Web API backend.
            </p>
          </div>
          <button
            type="button"
            onClick={() => void refetch()}
            disabled={isFetching}
            className="inline-flex items-center gap-2 rounded-md border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-50"
          >
            <RefreshCw className={`h-4 w-4 ${isFetching ? "animate-spin" : ""}`} />
            Refresh Status
          </button>
        </div>

        {isLoading && (
          <Card>
            <CardContent className="py-8 text-sm text-slate-600">
              Connecting to backend health endpoint...
            </CardContent>
          </Card>
        )}

        {isError && (
          <Card className="border-rose-200 bg-rose-50/40">
            <CardContent className="flex items-start gap-3 py-5">
              <AlertCircle className="mt-0.5 h-5 w-5 shrink-0 text-rose-600" />
              <div>
                <p className="text-sm font-semibold text-rose-900">
                  Backend API unreachable
                </p>
                <p className="mt-1 text-sm text-rose-700">
                  {error instanceof Error ? error.message : "Failed to reach /api/health."}
                </p>
              </div>
            </CardContent>
          </Card>
        )}

        {data && (
          <div className="grid gap-4 md:grid-cols-3">
            <Card>
              <CardHeader className="flex flex-row items-center justify-between">
                <CardTitle>API Service</CardTitle>
                <Activity className="h-4 w-4 text-slate-500" />
              </CardHeader>
              <CardContent className="space-y-2">
                <div className="flex items-center gap-2">
                  <CheckCircle2 className="h-4 w-4 text-emerald-600" />
                  <span className="text-sm font-medium">{data.status}</span>
                  <Badge variant="success">{data.environment}</Badge>
                </div>
                <p className="text-xs text-slate-500">
                  Organization: {data.organization}
                </p>
                <p className="text-xs text-slate-500">Version: {data.version}</p>
              </CardContent>
            </Card>

            <Card>
              <CardHeader className="flex flex-row items-center justify-between">
                <CardTitle>Database Layer</CardTitle>
                <Database className="h-4 w-4 text-slate-500" />
              </CardHeader>
              <CardContent className="space-y-2">
                <Badge variant="warning">{data.databaseStatus}</Badge>
                <p className="text-xs text-slate-600">
                  SQL Server &amp; EF Core migrations are scheduled for Phase 2.
                </p>
              </CardContent>
            </Card>

            <Card>
              <CardHeader className="flex flex-row items-center justify-between">
                <CardTitle>JWT Auth Configuration</CardTitle>
                <ShieldCheck className="h-4 w-4 text-slate-500" />
              </CardHeader>
              <CardContent className="space-y-2">
                <Badge variant={data.jwtSecretConfigured ? "success" : "warning"}>
                  {data.jwtSecretConfigured ? "Secret Configured" : "Awaiting Local .env Secret"}
                </Badge>
                <p className="text-xs text-slate-600">
                  Identity + JWT + RBAC endpoints will be enabled in Phase 3.
                </p>
              </CardContent>
            </Card>
          </div>
        )}
      </main>
    </div>
  );
}
