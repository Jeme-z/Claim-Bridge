import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AuthProvider } from "@/features/auth/AuthContext";
import { Permissions, RoleNames } from "@/lib/permissions";
import { ClaimDetailPage } from "./ClaimDetailPage";
import { ClaimsPage } from "./ClaimsPage";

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

describe("ClaimsPage and ClaimDetailPage", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("renders claims list and Register Claim action for ClaimsExecutive", async () => {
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
            jobTitle: "Insurance Claims Executive",
            departmentId: 1,
            departmentName: "Claims Operations",
            isActive: true,
            roles: [RoleNames.ClaimsExecutive],
            permissions: [Permissions.ClaimsRead, Permissions.ClaimsWrite, Permissions.ClaimsTransition],
          },
        });
      }
      if (url.includes("/api/claims")) {
        return jsonResponse({
          items: [
            {
              id: 7,
              claimNumber: "CLM-2026-00007",
              customerId: 10,
              customerCode: "CUST-2026-00010",
              customerName: "Aarti Menon",
              policyId: 5,
              policyNumber: "POL-MTR-2026-00005",
              policyCategory: "Motor",
              title: "Windshield Replacement",
              claimedAmount: 18500.0,
              approvedAmount: null,
              priority: "High",
              status: "Submitted",
              assignedToUserId: 3,
              assignedToName: "Siddharth Rao",
              incidentDate: "2026-12-09T00:00:00Z",
              submittedAt: "2026-12-10T09:00:00Z",
              createdAt: "2026-12-10T09:00:00Z",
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

    renderWithAuth(<ClaimsPage />);

    await waitFor(() => {
      expect(screen.getByText("CLM-2026-00007")).toBeInTheDocument();
    });
    expect(screen.getByText("Windshield Replacement")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /Register Claim/i })).toBeInTheDocument();
  });

  it("hides Approve/Reject buttons on ClaimDetailPage when user lacks claims.approve", async () => {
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
            jobTitle: "Insurance Claims Executive",
            departmentId: 1,
            departmentName: "Claims Operations",
            isActive: true,
            roles: [RoleNames.ClaimsExecutive],
            permissions: [Permissions.ClaimsRead, Permissions.ClaimsTransition],
          },
        });
      }
      if (url.endsWith("/api/claims/assignees")) {
        return jsonResponse([]);
      }
      if (url.endsWith("/api/claims/7")) {
        return jsonResponse({
          id: 7,
          claimNumber: "CLM-2026-00007",
          customerId: 10,
          customerCode: "CUST-2026-00010",
          customerName: "Aarti Menon",
          policyId: 5,
          policyNumber: "POL-MTR-2026-00005",
          policyCategory: "Motor",
          policyPlanName: "Motor Shield Plus",
          policyCoverageAmount: 500000.0,
          assignedToUserId: 3,
          assignedToName: "Siddharth Rao",
          title: "Windshield Replacement",
          description: "Cracked front windshield due to highway stone impact.",
          incidentDate: "2026-12-09T00:00:00Z",
          submittedAt: "2026-12-10T09:00:00Z",
          claimedAmount: 18500.0,
          approvedAmount: null,
          priority: "High",
          status: "ApprovalPending",
          allowedNextStatuses: ["UnderReview", "Approved", "Rejected"],
          closedAt: null,
          rowVersion: "AAAAAAAAB9E=",
          createdAt: "2026-12-10T09:00:00Z",
          updatedAt: "2026-12-10T09:00:00Z",
          statusHistory: [],
        });
      }
      return jsonResponse({}, 404);
    });

    renderWithAuth(
      <Routes>
        <Route path="/claims/:id" element={<ClaimDetailPage />} />
      </Routes>,
      ["/claims/7"]
    );

    await waitFor(() => {
      expect(screen.getByText(/CLM-2026-00007/)).toBeInTheDocument();
    });
    expect(screen.getByRole("button", { name: /Move to UnderReview/i })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Move to Approved/i })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Move to Rejected/i })).not.toBeInTheDocument();
  });
});
