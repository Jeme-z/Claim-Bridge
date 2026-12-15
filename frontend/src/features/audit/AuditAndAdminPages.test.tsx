import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AdminPage } from "@/features/admin/AdminPage";
import { AuthProvider } from "@/features/auth/AuthContext";
import { Permissions, RoleNames } from "@/lib/permissions";
import { AuditPage } from "./AuditPage";

function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

function renderWithAuth(ui: React.ReactElement) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });

  return render(
    <QueryClientProvider client={client}>
      <AuthProvider>
        <MemoryRouter>{ui}</MemoryRouter>
      </AuthProvider>
    </QueryClientProvider>
  );
}

describe("AuditPage and AdminPage", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("renders AuditPage with operational audit logs and disclaimer", async () => {
    vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith("/api/auth/refresh")) {
        return jsonResponse({
          accessToken: "jwt",
          accessTokenExpiresAtUtc: "2026-12-13T18:00:00Z",
          user: {
            id: 7,
            employeeCode: "EMP-1007",
            fullName: "Karthik Iyer",
            email: "finance@abcassurance.local",
            jobTitle: "Financial Operations Analyst",
            departmentId: 3,
            departmentName: "Financial Operations",
            isActive: true,
            roles: [RoleNames.FinancialAnalyst],
            permissions: [Permissions.AuditRead],
          },
        });
      }
      if (url.includes("/api/audit/logs")) {
        return jsonResponse({
          items: [
            {
              id: 101,
              userId: 2,
              userEmail: "manager@abcassurance.local",
              actorName: "Priya Nair",
              action: "ClaimApprovalDecided",
              entityType: "Claim",
              entityId: "7",
              oldValuesJson: null,
              newValuesJson: "{\"Decision\":\"Approved\"}",
              ipAddress: "127.0.0.1",
              correlationId: null,
              occurredAt: "2026-12-13T10:00:00Z",
            },
          ],
          totalCount: 1,
          page: 1,
          pageSize: 15,
          totalPages: 1,
        });
      }
      return jsonResponse({}, 404);
    });

    renderWithAuth(<AuditPage />);

    await waitFor(() => {
      expect(screen.getByText("ClaimApprovalDecided")).toBeInTheDocument();
    });
    expect(screen.getByText(/Operational Audit Simulation:/i)).toBeInTheDocument();
    expect(screen.getByText("Priya Nair")).toBeInTheDocument();
  });

  it("renders AdminPage employee directory and management tabs", async () => {
    vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith("/api/auth/refresh")) {
        return jsonResponse({
          accessToken: "jwt",
          accessTokenExpiresAtUtc: "2026-12-13T18:00:00Z",
          user: {
            id: 1,
            employeeCode: "EMP-1001",
            fullName: "Arjun Mehta",
            email: "admin@abcassurance.local",
            jobTitle: "System Administrator",
            departmentId: 5,
            departmentName: "System Administration",
            isActive: true,
            roles: [RoleNames.SystemAdmin],
            permissions: [
              Permissions.UsersManage,
              Permissions.RolesManage,
              Permissions.DepartmentsManage,
              Permissions.AdminSettings,
            ],
          },
        });
      }
      if (url.includes("/api/users")) {
        return jsonResponse([
          {
            id: 1,
            employeeCode: "EMP-1001",
            fullName: "Arjun Mehta",
            email: "admin@abcassurance.local",
            jobTitle: "System Administrator",
            departmentId: 5,
            departmentName: "System Administration",
            isActive: true,
            roles: ["SystemAdmin"],
          },
        ]);
      }
      if (url.endsWith("/api/departments")) {
        return jsonResponse([{ id: 5, code: "IT-ADM", name: "System Administration", isActive: true }]);
      }
      return jsonResponse([], 200);
    });

    renderWithAuth(<AdminPage />);

    await waitFor(() => {
      expect(screen.getByText("Arjun Mehta")).toBeInTheDocument();
    });
    expect(screen.getByRole("button", { name: /System Settings/i })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /New Employee/i })).toBeInTheDocument();
  });
});
