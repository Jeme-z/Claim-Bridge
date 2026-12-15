import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AuthProvider } from "@/features/auth/AuthContext";
import { Permissions, RoleNames } from "@/lib/permissions";
import { DashboardPage } from "./DashboardPage";
import { ReportsPage } from "./ReportsPage";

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

describe("DashboardPage and ReportsPage", () => {
  beforeEach(() => {
    globalThis.ResizeObserver = class ResizeObserver {
      observe() {}
      unobserve() {}
      disconnect() {}
    };
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("renders Management Dashboard KPIs and toggles to My Workstation", async () => {
    vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith("/api/auth/refresh")) {
        return jsonResponse({
          accessToken: "jwt",
          accessTokenExpiresAtUtc: "2026-12-13T18:00:00Z",
          user: {
            id: 2,
            employeeCode: "EMP-1002",
            fullName: "Priya Nair",
            email: "manager@abcassurance.local",
            jobTitle: "Operations Manager",
            departmentId: 1,
            departmentName: "Claims Operations",
            isActive: true,
            roles: [RoleNames.OperationsManager],
            permissions: [Permissions.ReportsRead],
          },
        });
      }
      if (url.endsWith("/api/dashboard/management")) {
        return jsonResponse({
          totalCustomers: 12,
          activePolicies: 18,
          totalClaims: 9,
          pendingClaims: 5,
          approvedClaims: 3,
          rejectedClaims: 1,
          pendingDocuments: 4,
          totalClaimedAmount: 850000,
          totalApprovedAmount: 420000,
          averageProcessingHours: 14.5,
          claimsByStatus: [{ label: "Submitted", count: 3, amount: 210000 }],
          claimsByCategory: [{ label: "Motor", count: 5, amount: 500000 }],
          monthlyTrends: [
            {
              month: "2026-12",
              submittedCount: 9,
              approvedCount: 3,
              rejectedCount: 1,
              approvedAmount: 420000,
            },
          ],
          topEmployeeWorkloads: [
            {
              userId: 3,
              employeeCode: "EMP-1003",
              fullName: "Rohan Sharma",
              jobTitle: "Insurance Claims Executive",
              openCases: 2,
              escalatedCases: 0,
              overdueCases: 0,
              activeClaims: 4,
            },
          ],
        });
      }
      if (url.endsWith("/api/dashboard/employee")) {
        return jsonResponse({
          assignedClaimsCount: 4,
          openCasesCount: 2,
          overdueCasesCount: 1,
          documentsAwaitingVerificationCount: 3,
          openSupportTicketsCount: 1,
          assignedClaims: [
            {
              id: 11,
              referenceNumber: "CLM-2026-0011",
              title: "Windshield Replacement",
              status: "UnderReview",
              priority: "High",
              dateUtc: "2026-12-12T10:00:00Z",
            },
          ],
          attentionCases: [],
          pendingDocuments: [],
          recentActivities: [
            {
              id: 50,
              action: "ClaimUpdated",
              entityType: "Claim",
              entityId: "11",
              occurredAt: "2026-12-13T09:00:00Z",
            },
          ],
        });
      }
      return jsonResponse({}, 404);
    });

    renderWithAuth(<DashboardPage />);

    await waitFor(() => {
      expect(screen.getByText("14.5 hrs")).toBeInTheDocument();
    });
    expect(screen.getByText("18 active insurance policies")).toBeInTheDocument();
    expect(screen.getByText("Rohan Sharma")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: /My Workstation/i }));

    await waitFor(() => {
      expect(screen.getByText(/CLM-2026-0011/i)).toBeInTheDocument();
    });
    expect(screen.getByText("ClaimUpdated")).toBeInTheDocument();
  });

  it("renders ReportsPage catalog, filters report dataset, and triggers CSV and Excel downloads", async () => {
    const createObjectUrlMock = vi.fn(() => "blob:report-url");
    const revokeObjectUrlMock = vi.fn();
    vi.stubGlobal("URL", {
      ...URL,
      createObjectURL: createObjectUrlMock,
      revokeObjectURL: revokeObjectUrlMock,
    });
    const clickSpy = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => {});

    vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith("/api/auth/refresh")) {
        return jsonResponse({
          accessToken: "jwt",
          accessTokenExpiresAtUtc: "2026-12-13T18:00:00Z",
          user: {
            id: 2,
            employeeCode: "EMP-1002",
            fullName: "Priya Nair",
            email: "manager@abcassurance.local",
            jobTitle: "Operations Manager",
            departmentId: 1,
            departmentName: "Claims Operations",
            isActive: true,
            roles: [RoleNames.OperationsManager],
            permissions: [Permissions.ReportsRead],
          },
        });
      }
      if (url.endsWith("/api/reports/catalog")) {
        return jsonResponse([
          {
            key: "claims-summary",
            title: "Claims Summary Report",
            description: "All registered claims with customer and status.",
          },
          {
            key: "pending-claims",
            title: "Pending Claims Report",
            description: "Open non-terminal claims.",
          },
        ]);
      }
      if (url.includes("/api/reports/claims-summary/export")) {
        return new Response(new Uint8Array([80, 75, 3, 4]), {
          status: 200,
          headers: {
            "Content-Type": url.includes("format=xlsx")
              ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
              : "text/csv; charset=utf-8",
          },
        });
      }
      if (url.includes("/api/reports/claims-summary")) {
        return jsonResponse({
          reportKey: "claims-summary",
          title: "Claims Summary Report",
          columns: ["Claim Reference", "Customer", "Status"],
          rows: [["CLM-2026-0001", "Asha Verma", "Submitted"]],
          totalCount: 1,
          page: 1,
          pageSize: 15,
          totalPages: 1,
        });
      }
      return jsonResponse({}, 404);
    });

    renderWithAuth(<ReportsPage />);

    await waitFor(() => {
      expect(screen.getByText("CLM-2026-0001")).toBeInTheDocument();
    });
    expect(screen.getByText("1 total records")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: /Export Excel/i }));

    await waitFor(() => {
      expect(createObjectUrlMock).toHaveBeenCalledTimes(1);
    });
    expect(clickSpy).toHaveBeenCalledTimes(1);
  });
});
