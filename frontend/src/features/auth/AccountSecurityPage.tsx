import { zodResolver } from "@hookform/resolvers/zod";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Shield, Trash2 } from "lucide-react";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { z } from "zod";
import { DataTable, type DataColumn } from "@/components/shared/DataTable";
import { ErrorBanner } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input, Label } from "@/components/ui/input";
import { apiRequest } from "@/lib/api";
import { useAuth } from "./AuthContext";
import type { UserSession } from "./authTypes";

const changePasswordSchema = z.object({
  currentPassword: z.string().min(1, "Current password is required."),
  newPassword: z.string().min(10, "New password must be at least 10 characters.").max(128),
});

export function AccountSecurityPage() {
  const { user, logout } = useAuth();
  const queryClient = useQueryClient();
  const [passwordMessage, setPasswordMessage] = useState<string | null>(null);
  const [passwordError, setPasswordError] = useState<string | null>(null);

  const sessionsQuery = useQuery({
    queryKey: ["auth-sessions"],
    queryFn: () => apiRequest<UserSession[]>("/api/auth/sessions"),
  });

  const revokeMutation = useMutation({
    mutationFn: (sessionId: number) =>
      apiRequest<void>(`/api/auth/sessions/${sessionId}`, { method: "DELETE" }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["auth-sessions"] }),
  });

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<z.infer<typeof changePasswordSchema>>({
    resolver: zodResolver(changePasswordSchema),
  });

  const onChangePassword = async (values: z.infer<typeof changePasswordSchema>) => {
    setPasswordError(null);
    setPasswordMessage(null);
    try {
      await apiRequest<void>("/api/auth/change-password", {
        method: "POST",
        body: JSON.stringify(values),
      });
      reset();
      setPasswordMessage("Password changed and all sessions revoked. Please sign in again.");
      await logout();
    } catch (err) {
      setPasswordError(err instanceof Error ? err.message : "Failed to change password.");
    }
  };

  const columns: DataColumn<UserSession>[] = [
    {
      key: "jti",
      header: "Session ID",
      render: (s) => <span className="font-mono text-xs">{s.jti.slice(0, 12)}...</span>,
    },
    {
      key: "ip",
      header: "IP Address",
      render: (s) => <span className="text-xs text-slate-600">{s.ipAddress || "Unknown"}</span>,
    },
    {
      key: "created",
      header: "Started (UTC)",
      render: (s) => (
        <span className="text-xs tabular-nums">{new Date(s.createdAt).toLocaleString()}</span>
      ),
    },
    {
      key: "status",
      header: "Status",
      render: (s) => <StatusBadge status={s.isActive ? "Active" : "Revoked"} />,
    },
    {
      key: "actions",
      header: "Actions",
      align: "right",
      render: (s) =>
        s.isActive ? (
          <Button
            variant="secondary"
            size="sm"
            disabled={revokeMutation.isPending}
            onClick={() => revokeMutation.mutate(s.id)}
          >
            <Trash2 className="h-3.5 w-3.5" />
            Revoke
          </Button>
        ) : (
          <span className="text-xs text-slate-400">Ended</span>
        ),
    },
  ];

  return (
    <div className="space-y-6">
      <PageHeader
        title="Account & Session Security"
        description="Review active refresh sessions and manage your employee credentials."
        badgeText={user?.employeeCode}
      />

      <div className="grid gap-6 lg:grid-cols-3">
        <Card className="lg:col-span-1">
          <CardHeader>
            <CardTitle className="flex items-center gap-2">
              <Shield className="h-4 w-4 text-slate-500" />
              Change Password
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            {passwordError && <ErrorBanner message={passwordError} />}
            {passwordMessage && (
              <div className="rounded border border-emerald-200 bg-emerald-50 p-3 text-xs text-emerald-900">
                {passwordMessage}
              </div>
            )}
            <form onSubmit={handleSubmit(onChangePassword)} className="space-y-3" noValidate>
              <div className="space-y-1">
                <Label htmlFor="curr-pwd">Current Password</Label>
                <Input id="curr-pwd" type="password" {...register("currentPassword")} />
                {errors.currentPassword && (
                  <p className="text-xs text-rose-600">{errors.currentPassword.message}</p>
                )}
              </div>
              <div className="space-y-1">
                <Label htmlFor="new-pwd">New Password</Label>
                <Input id="new-pwd" type="password" {...register("newPassword")} />
                {errors.newPassword && (
                  <p className="text-xs text-rose-600">{errors.newPassword.message}</p>
                )}
              </div>
              <Button type="submit" className="w-full" disabled={isSubmitting}>
                {isSubmitting ? "Updating..." : "Update Password"}
              </Button>
            </form>
          </CardContent>
        </Card>

        <div className="space-y-3 lg:col-span-2">
          <h2 className="text-sm font-semibold text-slate-900">Recent Refresh Sessions</h2>
          {sessionsQuery.isError && (
            <ErrorBanner
              message={
                sessionsQuery.error instanceof Error
                  ? sessionsQuery.error.message
                  : "Unable to load sessions."
              }
              onRetry={() => void sessionsQuery.refetch()}
            />
          )}
          <DataTable
            columns={columns}
            data={sessionsQuery.data ?? []}
            rowKey={(s) => s.id}
            isLoading={sessionsQuery.isLoading}
            emptyTitle="No recorded sessions"
            emptyDescription="Active login sessions will appear here."
          />
        </div>
      </div>
    </div>
  );
}
