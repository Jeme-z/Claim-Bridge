import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { BrowserRouter, Navigate, Route, Routes } from "react-router-dom";
import { AppShell } from "@/components/layout/AppShell";
import { AppErrorBoundary } from "@/components/shared/AppErrorBoundary";
import { AccountSecurityPage } from "@/features/auth/AccountSecurityPage";
import { AuthProvider } from "@/features/auth/AuthContext";
import { LoginPage } from "@/features/auth/LoginPage";
import { ForgotPasswordPage, ResetPasswordPage } from "@/features/auth/PasswordResetPages";
import { AdminPage } from "@/features/admin/AdminPage";
import { ApprovalsPage } from "@/features/approvals/ApprovalsPage";
import { AuditPage } from "@/features/audit/AuditPage";
import { ProtectedRoute, RequirePermission } from "@/features/auth/RouteGuards";
import { CaseDetailPage } from "@/features/cases/CaseDetailPage";
import { CasesPage } from "@/features/cases/CasesPage";
import { ClaimDetailPage } from "@/features/claims/ClaimDetailPage";
import { ClaimsPage } from "@/features/claims/ClaimsPage";
import { CustomerDetailPage } from "@/features/customers/CustomerDetailPage";
import { CustomersPage } from "@/features/customers/CustomersPage";
import { DocumentDetailPage } from "@/features/documents/DocumentDetailPage";
import { DocumentsPage } from "@/features/documents/DocumentsPage";
import { FoundationStatusPage } from "@/features/foundation/FoundationStatusPage";
import { DashboardPage } from "@/features/reporting/DashboardPage";
import { ReportsPage } from "@/features/reporting/ReportsPage";
import { PoliciesPage } from "@/features/policies/PoliciesPage";
import { PolicyDetailPage } from "@/features/policies/PolicyDetailPage";
import { SupportPage } from "@/features/support/SupportPage";
import { TicketDetailPage } from "@/features/support/TicketDetailPage";
import { Permissions } from "@/lib/permissions";

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      refetchOnWindowFocus: false,
    },
  },
});

export function App() {
  return (
    <AppErrorBoundary>
      <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <BrowserRouter>
          <Routes>
            <Route path="/login" element={<LoginPage />} />
            <Route path="/forgot-password" element={<ForgotPasswordPage />} />
            <Route path="/reset-password" element={<ResetPasswordPage />} />

            <Route
              path="/"
              element={
                <ProtectedRoute>
                  <AppShell />
                </ProtectedRoute>
              }
            >
              <Route index element={<DashboardPage />} />
              <Route
                path="customers"
                element={
                  <RequirePermission permission={Permissions.CustomersRead}>
                    <CustomersPage />
                  </RequirePermission>
                }
              />
              <Route
                path="customers/:id"
                element={
                  <RequirePermission permission={Permissions.CustomersRead}>
                    <CustomerDetailPage />
                  </RequirePermission>
                }
              />
              <Route
                path="policies"
                element={
                  <RequirePermission permission={Permissions.PoliciesRead}>
                    <PoliciesPage />
                  </RequirePermission>
                }
              />
              <Route
                path="policies/:id"
                element={
                  <RequirePermission permission={Permissions.PoliciesRead}>
                    <PolicyDetailPage />
                  </RequirePermission>
                }
              />
              <Route
                path="claims"
                element={
                  <RequirePermission permission={Permissions.ClaimsRead}>
                    <ClaimsPage />
                  </RequirePermission>
                }
              />
              <Route
                path="claims/:id"
                element={
                  <RequirePermission permission={Permissions.ClaimsRead}>
                    <ClaimDetailPage />
                  </RequirePermission>
                }
              />
              <Route
                path="documents"
                element={
                  <RequirePermission permission={Permissions.DocumentsRead}>
                    <DocumentsPage />
                  </RequirePermission>
                }
              />
              <Route
                path="documents/:id"
                element={
                  <RequirePermission permission={Permissions.DocumentsRead}>
                    <DocumentDetailPage />
                  </RequirePermission>
                }
              />
              <Route
                path="cases"
                element={
                  <RequirePermission permission={Permissions.CasesRead}>
                    <CasesPage />
                  </RequirePermission>
                }
              />
              <Route
                path="cases/:id"
                element={
                  <RequirePermission permission={Permissions.CasesRead}>
                    <CaseDetailPage />
                  </RequirePermission>
                }
              />
              <Route
                path="approvals"
                element={
                  <RequirePermission permission={Permissions.ClaimsApprove}>
                    <ApprovalsPage />
                  </RequirePermission>
                }
              />
              <Route
                path="support"
                element={
                  <RequirePermission permission={Permissions.SupportRead}>
                    <SupportPage />
                  </RequirePermission>
                }
              />
              <Route
                path="support/:id"
                element={
                  <RequirePermission permission={Permissions.SupportRead}>
                    <TicketDetailPage />
                  </RequirePermission>
                }
              />
              <Route
                path="audit"
                element={
                  <RequirePermission permission={Permissions.AuditRead}>
                    <AuditPage />
                  </RequirePermission>
                }
              />
              <Route
                path="reports"
                element={
                  <RequirePermission permission={Permissions.ReportsRead}>
                    <ReportsPage />
                  </RequirePermission>
                }
              />
              <Route
                path="admin/users"
                element={
                  <RequirePermission permission={Permissions.UsersManage}>
                    <AdminPage />
                  </RequirePermission>
                }
              />
              <Route path="account" element={<AccountSecurityPage />} />
              <Route path="system-health" element={<FoundationStatusPage />} />
            </Route>

            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </BrowserRouter>
      </AuthProvider>
    </QueryClientProvider>
    </AppErrorBoundary>
  );
}

export default App;
