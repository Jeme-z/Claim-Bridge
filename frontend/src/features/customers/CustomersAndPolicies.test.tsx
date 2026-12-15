import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AuthProvider } from "@/features/auth/AuthContext";
import { PoliciesPage } from "@/features/policies/PoliciesPage";
import { Permissions, RoleNames } from "@/lib/permissions";
import { CustomersPage } from "./CustomersPage";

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

describe("CustomersPage and PoliciesPage", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("renders customers list and hides register button for read-only role", async () => {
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
            permissions: [Permissions.CustomersRead, Permissions.PoliciesRead],
          },
        });
      }
      if (url.includes("/api/customers")) {
        return jsonResponse({
          items: [
            {
              id: 10,
              customerCode: "CUST-2026-00010",
              fullName: "Aarti Menon",
              email: "aarti@example.com",
              phone: "+91-9810010010",
              city: "Kochi",
              state: "Kerala",
              status: "Active",
              kycStatus: "Verified",
              policyCount: 2,
              claimCount: 0,
              createdAt: "2026-12-10T10:00:00Z",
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

    renderWithAuth(<CustomersPage />);

    await waitFor(() => {
      expect(screen.getByText("CUST-2026-00010")).toBeInTheDocument();
    });
    expect(screen.getByText("Aarti Menon")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Register Customer/i })).not.toBeInTheDocument();
  });

  it("renders policies table with formatted decimal coverage and Issue Policy action", async () => {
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
            permissions: [Permissions.PoliciesRead, Permissions.PoliciesWrite],
          },
        });
      }
      if (url.includes("/api/policies")) {
        return jsonResponse({
          items: [
            {
              id: 5,
              policyNumber: "POL-MTR-2026-00005",
              customerId: 10,
              customerCode: "CUST-2026-00010",
              customerName: "Aarti Menon",
              category: "Motor",
              planName: "Motor Shield Plus",
              coverageAmount: 500000.5,
              premiumAmount: 14250.25,
              startDate: "2026-01-01T00:00:00Z",
              expiryDate: "2027-01-01T00:00:00Z",
              status: "Active",
              claimCount: 0,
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

    renderWithAuth(<PoliciesPage />);

    await waitFor(() => {
      expect(screen.getByText("POL-MTR-2026-00005")).toBeInTheDocument();
    });
    expect(screen.getByText("Motor Shield Plus")).toBeInTheDocument();
    expect(screen.getByText(/5,00,000\.50/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /Issue Policy/i })).toBeInTheDocument();
  });
});
