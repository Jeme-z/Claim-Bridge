import { ShieldAlert } from "lucide-react";
import React from "react";
import { Navigate, useLocation } from "react-router-dom";
import { LoadingState } from "@/components/shared/FeedbackStates";
import { Card, CardContent } from "@/components/ui/card";
import { useAuth } from "./AuthContext";

export function ProtectedRoute({ children }: { children: React.ReactNode }) {
  const { isAuthenticated, isInitializing } = useAuth();
  const location = useLocation();

  if (isInitializing) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-slate-50 p-6">
        <div className="w-full max-w-sm">
          <LoadingState message="Verifying employee session..." />
        </div>
      </div>
    );
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" state={{ from: location.pathname }} replace />;
  }

  return <>{children}</>;
}

export function RequirePermission({
  permission,
  children,
}: {
  permission: string;
  children: React.ReactNode;
}) {
  const { hasPermission } = useAuth();

  if (!hasPermission(permission)) {
    return (
      <Card className="border-amber-200 bg-amber-50/40">
        <CardContent className="flex items-start gap-3 py-6">
          <ShieldAlert className="mt-0.5 h-5 w-5 shrink-0 text-amber-700" />
          <div>
            <h2 className="text-sm font-semibold text-slate-900">Access Restricted</h2>
            <p className="mt-1 text-sm text-slate-600">
              Your assigned role does not hold the <code className="font-mono text-xs">{permission}</code> permission required for this workspace.
            </p>
          </div>
        </CardContent>
      </Card>
    );
  }

  return <>{children}</>;
}
