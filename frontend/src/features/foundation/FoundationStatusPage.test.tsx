import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi, afterEach } from "vitest";
import { FoundationStatusPage } from "./FoundationStatusPage";

function renderWithQuery(ui: React.ReactElement) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(<QueryClientProvider client={client}>{ui}</QueryClientProvider>);
}

describe("FoundationStatusPage", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("renders live backend health status from /api/health", async () => {
    vi.spyOn(globalThis, "fetch").mockResolvedValueOnce(
      new Response(
        JSON.stringify({
          service: "ClaimBridge",
          organization: "ABC Assurance Services Pvt. Ltd.",
          status: "Healthy",
          environment: "Development",
          databaseStatus: "PendingPhase2Setup",
          jwtSecretConfigured: false,
          timestampUtc: "2026-12-13T12:00:00Z",
          version: "1.0.0.0",
        }),
        { status: 200, headers: { "Content-Type": "application/json" } }
      )
    );

    renderWithQuery(<FoundationStatusPage />);

    await waitFor(() => {
      expect(screen.getByText("Healthy")).toBeInTheDocument();
    });
    expect(screen.getByText(/Organization:\s*ABC Assurance Services Pvt\. Ltd\./)).toBeInTheDocument();
    expect(screen.getByText("PendingPhase2Setup")).toBeInTheDocument();
  });

  it("shows an error banner when backend API is unreachable", async () => {
    vi.spyOn(globalThis, "fetch").mockRejectedValueOnce(new Error("Network error"));

    renderWithQuery(<FoundationStatusPage />);

    await waitFor(() => {
      expect(screen.getByText("Backend API unreachable")).toBeInTheDocument();
    });
    expect(screen.getByText("Network error")).toBeInTheDocument();
  });
});
