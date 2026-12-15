import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AuthProvider } from "@/features/auth/AuthContext";
import { Permissions, RoleNames } from "@/lib/permissions";
import { SupportPage } from "./SupportPage";
import { TicketDetailPage } from "./TicketDetailPage";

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

describe("SupportPage and TicketDetailPage", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("renders support tickets list and New Support Ticket button", async () => {
    vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith("/api/auth/refresh")) {
        return jsonResponse({
          accessToken: "jwt",
          accessTokenExpiresAtUtc: "2026-12-13T18:00:00Z",
          user: {
            id: 8,
            employeeCode: "EMP-1008",
            fullName: "Meera Krishnan",
            email: "support@abcassurance.local",
            jobTitle: "Customer Service Associate",
            departmentId: 4,
            departmentName: "Customer Support",
            isActive: true,
            roles: [RoleNames.CustomerServiceAssociate],
            permissions: [Permissions.SupportRead, Permissions.SupportWrite],
          },
        });
      }
      if (url.includes("/api/support/tickets")) {
        return jsonResponse({
          items: [
            {
              id: 4,
              ticketNumber: "TKT-2026-00004",
              customerId: 10,
              customerCode: "CUST-2026-00010",
              customerName: "Aarti Menon",
              claimId: 7,
              claimNumber: "CLM-2026-00007",
              category: "ClaimInquiry",
              priority: "High",
              status: "Assigned",
              subject: "Status inquiry on windshield claim",
              assignedToUserId: 8,
              assignedToName: "Meera Krishnan",
              createdAt: "2026-12-12T10:00:00Z",
              resolvedAt: null,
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

    renderWithAuth(<SupportPage />);

    await waitFor(() => {
      expect(screen.getByText("TKT-2026-00004")).toBeInTheDocument();
    });
    expect(screen.getByText("Status inquiry on windshield claim")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /New Support Ticket/i })).toBeInTheDocument();
  });

  it("renders TicketDetailPage separating Internal Note from Customer Reply", async () => {
    vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith("/api/auth/refresh")) {
        return jsonResponse({
          accessToken: "jwt",
          accessTokenExpiresAtUtc: "2026-12-13T18:00:00Z",
          user: {
            id: 8,
            employeeCode: "EMP-1008",
            fullName: "Meera Krishnan",
            email: "support@abcassurance.local",
            jobTitle: "Customer Service Associate",
            departmentId: 4,
            departmentName: "Customer Support",
            isActive: true,
            roles: [RoleNames.CustomerServiceAssociate],
            permissions: [Permissions.SupportRead, Permissions.SupportWrite],
          },
        });
      }
      if (url.endsWith("/api/support/assignees")) {
        return jsonResponse([]);
      }
      if (url.endsWith("/api/support/tickets/4")) {
        return jsonResponse({
          id: 4,
          ticketNumber: "TKT-2026-00004",
          customerId: 10,
          customerCode: "CUST-2026-00010",
          customerName: "Aarti Menon",
          customerEmail: "aarti@example.com",
          claimId: 7,
          claimNumber: "CLM-2026-00007",
          category: "ClaimInquiry",
          priority: "High",
          status: "InProgress",
          assignedToUserId: 8,
          assignedToName: "Meera Krishnan",
          subject: "Status inquiry on windshield claim",
          description: "Policyholder asked for verification ETA.",
          resolutionNotes: null,
          rowVersion: "AAAAAAAAB9E=",
          createdAt: "2026-12-12T10:00:00Z",
          updatedAt: "2026-12-12T11:00:00Z",
          resolvedAt: null,
          messages: [
            {
              id: 1,
              authorUserId: 8,
              authorName: "Meera Krishnan",
              senderType: "Employee",
              isInternal: true,
              messageBody: "Checked with documentation team; ETA is 24h.",
              createdAt: "2026-12-12T10:30:00Z",
            },
            {
              id: 2,
              authorUserId: null,
              authorName: "Aarti Menon (Customer)",
              senderType: "CustomerSimulated",
              isInternal: false,
              messageBody: "Thank you, awaiting your update.",
              createdAt: "2026-12-12T11:00:00Z",
            },
          ],
        });
      }
      return jsonResponse({}, 404);
    });

    renderWithAuth(
      <Routes>
        <Route path="/support/:id" element={<TicketDetailPage />} />
      </Routes>,
      ["/support/4"]
    );

    await waitFor(() => {
      expect(screen.getByText(/TKT-2026-00004/)).toBeInTheDocument();
    });
    expect(screen.getByText("Internal Note")).toBeInTheDocument();
    expect(screen.getByText("Customer Reply")).toBeInTheDocument();
    expect(
      screen.getByText("Checked with documentation team; ETA is 24h.")
    ).toBeInTheDocument();
  });
});
