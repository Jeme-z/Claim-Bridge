import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AuthProvider } from "@/features/auth/AuthContext";
import { Permissions, RoleNames } from "@/lib/permissions";
import { ApprovalsPage } from "./ApprovalsPage";

function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

function renderApprovals() {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={client}>
      <AuthProvider>
        <MemoryRouter>
          <ApprovalsPage />
        </MemoryRouter>
      </AuthProvider>
    </QueryClientProvider>
  );
}

describe("ApprovalsPage", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("renders pending queue, opens decision panel, and validates mandatory reason", async () => {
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
            permissions: [Permissions.ClaimsRead, Permissions.ClaimsApprove],
          },
        });
      }
      if (url.includes("/api/approvals/pending")) {
        return jsonResponse({
          items: [
            {
              claimId: 7,
              claimNumber: "CLM-2026-00007",
              customerId: 10,
              customerName: "Aarti Menon",
              policyNumber: "POL-MTR-2026-00005",
              policyCategory: "Motor",
              policyCoverageAmount: 500000,
              title: "Windshield Replacement",
              claimedAmount: 18500,
              priority: "High",
              submittedAt: "2026-12-10T09:00:00Z",
              assignedReviewerUserId: 2,
              assignedReviewerName: "Priya Nair",
              verifiedDocumentCount: 2,
              totalDocumentCount: 2,
              rowVersion: "AAAAAAAAB9E=",
            },
          ],
          totalCount: 1,
          page: 1,
          pageSize: 10,
          totalPages: 1,
        });
      }
      if (url.includes("/api/approvals/history")) {
        return jsonResponse({
          items: [
            {
              id: 1,
              claimId: 4,
              claimNumber: "CLM-2026-00004",
              customerName: "Rohan Kulkarni",
              reviewerUserId: 7,
              reviewerName: "Karthik Iyer",
              decision: "Approved",
              decisionAmount: 22000,
              mandatoryReason: "Verified hospital bills",
              decidedAt: "2026-12-11T11:00:00Z",
            },
          ],
          totalCount: 1,
          page: 1,
          pageSize: 10,
          totalPages: 1,
        });
      }
      if (url.endsWith("/api/approvals/reviewers")) {
        return jsonResponse([
          { id: 2, employeeCode: "EMP-1002", fullName: "Priya Nair", jobTitle: "Operations Manager" },
        ]);
      }
      return jsonResponse({}, 404);
    });

    renderApprovals();

    await waitFor(() => {
      expect(screen.getByText("CLM-2026-00007")).toBeInTheDocument();
    });
    expect(screen.getByText("CLM-2026-00004")).toBeInTheDocument();
    expect(screen.getByText("Verified hospital bills")).toBeInTheDocument();

    const user = userEvent.setup();
    await user.click(screen.getByRole("button", { name: /Review & Decide/i }));

    expect(
      await screen.findByText(/Decision Panel — CLM-2026-00007/)
    ).toBeInTheDocument();

    // Submitting without mandatory reason shows inline error
    await user.click(screen.getByRole("button", { name: /Confirm Approved/i }));
    expect(
      await screen.findByText(/Provide a mandatory decision reason/i)
    ).toBeInTheDocument();
  });
});
