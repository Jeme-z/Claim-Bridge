import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { DataTable, type DataColumn } from "./DataTable";

interface RowItem {
  id: number;
  code: string;
  amount: string;
}

const columns: DataColumn<RowItem>[] = [
  { key: "code", header: "Code", render: (r) => r.code },
  { key: "amount", header: "Amount", align: "right", render: (r) => r.amount },
];

describe("DataTable", () => {
  it("renders loading and empty states cleanly", () => {
    const { rerender } = render(
      <DataTable columns={columns} data={[]} rowKey={(r) => r.id} isLoading />
    );
    expect(screen.getByText("Loading records...")).toBeInTheDocument();

    rerender(
      <DataTable
        columns={columns}
        data={[]}
        rowKey={(r) => r.id}
        emptyTitle="No claims found"
        emptyDescription="Create a claim to get started."
      />
    );
    expect(screen.getByText("No claims found")).toBeInTheDocument();
  });

  it("renders rows and handles pagination clicks", async () => {
    const onPageChange = vi.fn();
    render(
      <DataTable
        columns={columns}
        data={[{ id: 1, code: "CLM-2026-00001", amount: "45,000.00" }]}
        rowKey={(r) => r.id}
        page={1}
        totalPages={3}
        onPageChange={onPageChange}
      />
    );

    expect(screen.getByText("CLM-2026-00001")).toBeInTheDocument();
    expect(screen.getByText("Page 1 of 3")).toBeInTheDocument();

    const user = userEvent.setup();
    await user.click(screen.getByRole("button", { name: "Next" }));
    expect(onPageChange).toHaveBeenCalledWith(2);
  });
});
