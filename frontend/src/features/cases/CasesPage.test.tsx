import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AuthProvider } from "@/features/auth/AuthContext";
import { Permissions, RoleNames } from "@/lib/permissions";
import { CaseDetailPage } from "./CaseDetailPage";
import { CasesPage } from "./CasesPage";

function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

function renderWithAuth(ui: React.ReactElement, initialEntries = ["/"]) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });

  return render(
    <QueryClientProvider client={client}>
      <AuthProvider>
        <MemoryRouter initialEntries={initialEntries}>{ui}</MemoryRouter>
      </AuthProvider>
    </QueryClientProvider>
  );
}

describe("CasesPage and CaseDetailPage", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("renders operational cases with Overdue indicator and workload toggle", async () => {
    vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith("/api/auth/refresh")) {
        return jsonResponse({
          accessToken: "jwt",
          accessTokenExpiresAtUtc: "2026-12-13T18:00:00Z",
          user: {
            id: 6,
            employeeCode: "EMP-1006",
            fullName: "Neha Kapoor",
            email: "backoffice@abcassurance.local",
            jobTitle: "Back Office Executive",
            departmentId: 1,
            departmentName: "Claims Operations",
            isActive: true,
            roles: [RoleNames.BackOfficeExecutive],
            permissions: [Permissions.CasesRead, Permissions.CasesWrite, Permissions.CasesEscalate],
          },
        });
      }
      if (url.includes("/api/cases")) {
        return jsonResponse({
          items: [
            {
              id: 3,
              caseNumber: "CASE-2026-00003",
              claimId: 7,
              claimNumber: "CLM-2026-00007",
              customerId: 10,
              customerCode: "CUST-2026-00010",
              customerName: "Aarti Menon",
              title: "Hospital Bill Reconciliation",
              category: "Billing Audit",
              priority: "High",
              status: "InProgress",
              assignedToUserId: 6,
              assignedToName: "Neha Kapoor",
              escalatedToUserId: null,
              escalatedToName: null,
              dueDate: "2026-12-05T00:00:00Z",
              isOverdue: true,
              createdAt: "2026-12-01T10:00:00Z",
            },
          ],
          totalCount: 1,
          page: 1,
          pageSize: 10,
          totalPages: 1,
        });
      }
      return jsonResponse({}, 404);
    });

    renderWithAuth(<CasesPage />);

    await waitFor(() => {
      expect(screen.getByText("CASE-2026-00003")).toBeInTheDocument();
    });
    expect(screen.getByText("Hospital Bill Reconciliation")).toBeInTheDocument();
    expect(screen.getAllByText("Overdue").length).toBeGreaterThanOrEqual(2);
    expect(screen.getByRole("button", { name: /Employee Workload/i })).toBeInTheDocument();
  });

  it("hides Escalate Case panel when user lacks cases.escalate permission", async () => {
    vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith("/api/auth/refresh")) {
        return jsonResponse({
          accessToken: "jwt",
          accessTokenExpiresAtUtc: "2026-12-13T18:00:00Z",
          user: {
            id: 3,
            employeeCode: "EMP-1003",
            fullName: "Siddharth Rao",
            email: "claims@abcassurance.local",
            jobTitle: "Claims Executive",
            departmentId: 1,
            departmentName: "Claims Operations",
            isActive: true,
            roles: [RoleNames.ClaimsExecutive],
            permissions: [Permissions.CasesRead, Permissions.CasesWrite],
          },
        });
      }
      if (url.endsWith("/api/cases/assignees")) {
        return jsonResponse([]);
      }
      if (url.endsWith("/api/cases/3")) {
        return jsonResponse({
          id: 3,
          caseNumber: "CASE-2026-00003",
          claimId: 7,
          claimNumber: "CLM-2026-00007",
          customerId: 10,
          customerCode: "CUST-2026-00010",
          customerName: "Aarti Menon",
          title: "Hospital Bill Reconciliation",
          description: "Verify itemized room charges",
          category: "Billing Audit",
          priority: "High",
          status: "InProgress",
          assignedToUserId: 3,
          assignedToName: "Siddharth Rao",
          escalatedToUserId: null,
          escalatedToName: null,
          dueDate: "2026-12-20T00:00:00Z",
          isOverdue: false,
          rowVersion: "AAAAAAAAB9E=",
          createdAt: "2026-12-01T10:00:00Z",
          updatedAt: "2026-12-01T10:00:00Z",
          comments: [],
        });
      }
      return jsonResponse({}, 404);
    });

    renderWithAuth(
      <Routes>
        <Route path="/cases/:id" element={<CaseDetailPage />} />
      </Routes>,
      ["/cases/3"]
    );

    await waitFor(() => {
      expect(screen.getByText(/CASE-2026-00003/)).toBeInTheDocument();
    });
    expect(screen.getByRole("button", { name: /Post Note/i })).toBeInTheDocument();
    expect(screen.queryByText("Escalate Case")).not.toBeInTheDocument();
  });
});
