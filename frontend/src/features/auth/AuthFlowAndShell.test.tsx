import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AppShell } from "@/components/layout/AppShell";
import { Permissions, RoleNames } from "@/lib/permissions";
import { AuthProvider } from "./AuthContext";
import { LoginPage } from "./LoginPage";
import { ProtectedRoute, RequirePermission } from "./RouteGuards";

function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

function renderAuthRouter(initialEntries: string[] = ["/"]) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });

  return render(
    <QueryClientProvider client={client}>
      <AuthProvider>
        <MemoryRouter initialEntries={initialEntries}>
          <Routes>
            <Route path="/login" element={<LoginPage />} />
            <Route
              path="/"
              element={
                <ProtectedRoute>
                  <AppShell />
                </ProtectedRoute>
              }
            >
              <Route index element={<div>Workspace Home</div>} />
              <Route
                path="audit"
                element={
                  <RequirePermission permission={Permissions.AuditRead}>
                    <div>Audit Workspace</div>
                  </RequirePermission>
                }
              />
            </Route>
          </Routes>
        </MemoryRouter>
      </AuthProvider>
    </QueryClientProvider>
  );
}

describe("Auth routing, LoginPage, and AppShell RBAC", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("redirects unauthenticated user to /login and validates form inputs", async () => {
    vi.spyOn(globalThis, "fetch").mockResolvedValueOnce(jsonResponse({}, 401));

    renderAuthRouter(["/"]);

    await waitFor(() => {
      expect(screen.getByText("Sign in to your workstation")).toBeInTheDocument();
    });

    const user = userEvent.setup();
    await user.click(screen.getByRole("button", { name: "Sign in" }));

    expect(
      await screen.findByText("Enter a valid corporate email address.")
    ).toBeInTheDocument();
    expect(screen.getByText("Password is required.")).toBeInTheDocument();
  });

  it("filters sidebar navigation by permissions and blocks unauthorized routes", async () => {
    vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith("/api/auth/refresh")) {
        return jsonResponse({
          accessToken: "test-jwt-token",
          accessTokenExpiresAtUtc: "2026-12-13T15:00:00Z",
          user: {
            id: 3,
            employeeCode: "EMP-1003",
            fullName: "Siddharth Rao",
            email: "claims@abcassurance.local",
            jobTitle: "Insurance Claims Executive",
            departmentId: 1,
            departmentName: "Claims Operations",
            isActive: true,
            roles: [RoleNames.ClaimsExecutive],
            permissions: [Permissions.ClaimsRead, Permissions.DocumentsRead],
          },
        });
      }

      if (url.endsWith("/api/health")) {
        return jsonResponse({
          service: "ClaimBridge",
          organization: "ABC Assurance Services Pvt. Ltd.",
          status: "Healthy",
          environment: "Development",
          databaseStatus: "Connected",
          jwtSecretConfigured: true,
          timestampUtc: "2026-12-13T14:00:00Z",
          version: "1.0.0.0",
        });
      }

      return jsonResponse({}, 404);
    });

    renderAuthRouter(["/audit"]);

    // ClaimsExecutive sees Claims & Document Verification, but NOT Audit Logs or Employees & Roles
    expect(await screen.findByText("Access Restricted")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Claims" })).toBeInTheDocument();
    expect(
      screen.getByRole("link", { name: "Document Verification" })
    ).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Audit Logs" })).not.toBeInTheDocument();
    expect(
      screen.queryByRole("link", { name: "Employees & Roles" })
    ).not.toBeInTheDocument();
  });
});
