import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AuthProvider } from "@/features/auth/AuthContext";
import { Permissions, RoleNames } from "@/lib/permissions";
import { DocumentDetailPage } from "./DocumentDetailPage";
import { DocumentsPage } from "./DocumentsPage";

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

describe("DocumentsPage and DocumentDetailPage", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("renders uploaded documents list and Upload action for DocumentationExecutive", async () => {
    vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith("/api/auth/refresh")) {
        return jsonResponse({
          accessToken: "jwt",
          accessTokenExpiresAtUtc: "2026-12-13T18:00:00Z",
          user: {
            id: 4,
            employeeCode: "EMP-1004",
            fullName: "Ananya Deshmukh",
            email: "docs@abcassurance.local",
            jobTitle: "Documentation Executive",
            departmentId: 2,
            departmentName: "KYC & Documentation",
            isActive: true,
            roles: [RoleNames.DocumentationExecutive],
            permissions: [
              Permissions.DocumentsRead,
              Permissions.DocumentsUpload,
              Permissions.DocumentsVerify,
            ],
          },
        });
      }
      if (url.includes("/api/documents")) {
        return jsonResponse({
          items: [
            {
              id: 12,
              claimId: 7,
              claimNumber: "CLM-2026-00007",
              customerId: 10,
              customerCode: "CUST-2026-00010",
              customerName: "Aarti Menon",
              category: "RepairEstimate",
              originalFileName: "garage-quote.pdf",
              contentType: "application/pdf",
              fileSizeBytes: 24576,
              status: "Received",
              version: 1,
              assignedVerifierUserId: 4,
              assignedVerifierName: "Ananya Deshmukh",
              uploadedAt: "2026-12-12T08:30:00Z",
              verifiedAt: null,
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

    renderWithAuth(<DocumentsPage />);

    await waitFor(() => {
      expect(screen.getByText("garage-quote.pdf")).toBeInTheDocument();
    });
    expect(screen.getByText("CLM-2026-00007")).toBeInTheDocument();
    expect(screen.getAllByText("Received").length).toBeGreaterThanOrEqual(2);
    expect(screen.getByRole("button", { name: /Upload Document/i })).toBeInTheDocument();
  });

  it("renders DocumentDetailPage checklist, SHA-256 checksum, and verification controls", async () => {
    vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith("/api/auth/refresh")) {
        return jsonResponse({
          accessToken: "jwt",
          accessTokenExpiresAtUtc: "2026-12-13T18:00:00Z",
          user: {
            id: 4,
            employeeCode: "EMP-1004",
            fullName: "Ananya Deshmukh",
            email: "docs@abcassurance.local",
            jobTitle: "Documentation Executive",
            departmentId: 2,
            departmentName: "KYC & Documentation",
            isActive: true,
            roles: [RoleNames.DocumentationExecutive],
            permissions: [Permissions.DocumentsRead, Permissions.DocumentsVerify],
          },
        });
      }
      if (url.endsWith("/api/documents/verifiers")) {
        return jsonResponse([]);
      }
      if (url.endsWith("/api/documents/12")) {
        return jsonResponse({
          id: 12,
          claimId: 7,
          claimNumber: "CLM-2026-00007",
          customerId: 10,
          customerCode: "CUST-2026-00010",
          customerName: "Aarti Menon",
          category: "RepairEstimate",
          originalFileName: "garage-quote.pdf",
          contentType: "application/pdf",
          fileSizeBytes: 24576,
          sha256Checksum: "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
          status: "UnderVerification",
          assignedVerifierUserId: 4,
          assignedVerifierName: "Ananya Deshmukh",
          uploadedByUserId: 3,
          uploadedByName: "Siddharth Rao",
          reviewerComments: null,
          rejectionReason: null,
          version: 1,
          replacesDocumentId: null,
          rowVersion: "AAAAAAAAB9E=",
          uploadedAt: "2026-12-12T08:30:00Z",
          verifiedAt: null,
          checklistItems: [
            {
              id: 1,
              checkName: "Garage GSTIN visible",
              isPassed: true,
              notes: "Matched",
              checkedByUserId: 4,
              checkedByName: "Ananya Deshmukh",
              checkedAt: "2026-12-12T09:00:00Z",
            },
          ],
          accessHistory: [],
        });
      }
      return jsonResponse({}, 404);
    });

    renderWithAuth(
      <Routes>
        <Route path="/documents/:id" element={<DocumentDetailPage />} />
      </Routes>,
      ["/documents/12"]
    );

    await waitFor(() => {
      expect(screen.getByText(/garage-quote\.pdf \(v1\)/)).toBeInTheDocument();
    });
    expect(screen.getByText("Garage GSTIN visible")).toBeInTheDocument();
    expect(
      screen.getByText("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855")
    ).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /Mark Verified/i })).toBeInTheDocument();
  });
});
