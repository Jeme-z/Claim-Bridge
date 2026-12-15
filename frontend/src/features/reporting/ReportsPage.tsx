import { useMemo, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Download, FileSpreadsheet, Filter, Search } from "lucide-react";
import { EmptyState, ErrorBanner, LoadingState } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { apiDownloadBlob, apiRequest } from "@/lib/api";
import type { ReportCatalogItem, ReportPageData } from "./reportingTypes";

export function ReportsPage() {
  const [selectedKey, setSelectedKey] = useState("claims-summary");
  const [fromDate, setFromDate] = useState("");
  const [toDate, setToDate] = useState("");
  const [status, setStatus] = useState("");
  const [search, setSearch] = useState("");
  const [appliedFilters, setAppliedFilters] = useState({
    fromDate: "",
    toDate: "",
    status: "",
    search: "",
  });
  const [page, setPage] = useState(1);
  const [exportingFormat, setExportingFormat] = useState<"csv" | "xlsx" | null>(null);
  const [exportError, setExportError] = useState<string | null>(null);

  const catalogQuery = useQuery({
    queryKey: ["reports", "catalog"],
    queryFn: () => apiRequest<ReportCatalogItem[]>("/api/reports/catalog"),
  });

  const queryParams = useMemo(() => {
    const params = new URLSearchParams();
    if (appliedFilters.fromDate) {
      params.set("fromUtc", `${appliedFilters.fromDate}T00:00:00Z`);
    }
    if (appliedFilters.toDate) {
      params.set("toUtc", `${appliedFilters.toDate}T23:59:59Z`);
    }
    if (appliedFilters.status.trim()) {
      params.set("status", appliedFilters.status.trim());
    }
    if (appliedFilters.search.trim()) {
      params.set("search", appliedFilters.search.trim());
    }
    return params;
  }, [appliedFilters]);

  const reportQuery = useQuery({
    queryKey: ["reports", selectedKey, page, queryParams.toString()],
    queryFn: () => {
      const params = new URLSearchParams(queryParams);
      params.set("page", String(page));
      params.set("pageSize", "15");
      return apiRequest<ReportPageData>(`/api/reports/${selectedKey}?${params.toString()}`);
    },
  });

  const activeCatalogItem = catalogQuery.data?.find((item) => item.key === selectedKey);

  const handleApplyFilters = (event: React.FormEvent) => {
    event.preventDefault();
    setPage(1);
    setAppliedFilters({ fromDate, toDate, status, search });
  };

  const handleClearFilters = () => {
    setFromDate("");
    setToDate("");
    setStatus("");
    setSearch("");
    setPage(1);
    setAppliedFilters({ fromDate: "", toDate: "", status: "", search: "" });
  };

  const handleExport = async (format: "csv" | "xlsx") => {
    setExportError(null);
    setExportingFormat(format);
    try {
      const params = new URLSearchParams(queryParams);
      params.set("format", format);
      const { blob } = await apiDownloadBlob(
        `/api/reports/${selectedKey}/export?${params.toString()}`
      );
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement("a");
      anchor.href = url;
      anchor.download = `claimbridge-${selectedKey}.${format}`;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      URL.revokeObjectURL(url);
    } catch (error) {
      setExportError(
        error instanceof Error ? error.message : `Failed to export ${format.toUpperCase()} file.`
      );
    } finally {
      setExportingFormat(null);
    }
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title="MIS & Operational Reporting"
        badgeText="SQL Server Backed"
        description="Generate audit-logged operational reports with date, status, and search filters, and export to CSV or Excel."
        actions={
          <div className="flex flex-wrap items-center gap-2">
            <Button
              type="button"
              variant="secondary"
              size="sm"
              disabled={exportingFormat !== null}
              onClick={() => void handleExport("csv")}
            >
              <Download className="h-3.5 w-3.5" />
              {exportingFormat === "csv" ? "Exporting CSV..." : "Export CSV"}
            </Button>
            <Button
              type="button"
              size="sm"
              disabled={exportingFormat !== null}
              onClick={() => void handleExport("xlsx")}
            >
              <FileSpreadsheet className="h-3.5 w-3.5" />
              {exportingFormat === "xlsx" ? "Exporting Excel..." : "Export Excel"}
            </Button>
          </div>
        }
      />

      {exportError && <ErrorBanner title="Export failed" message={exportError} />}

      <div className="grid gap-6 lg:grid-cols-12">
        <div className="lg:col-span-3">
          <Card>
            <CardHeader>
              <CardTitle>Report Catalog</CardTitle>
            </CardHeader>
            <CardContent className="space-y-1.5">
              {catalogQuery.isLoading ? (
                <p className="text-xs text-slate-500">Loading catalog...</p>
              ) : catalogQuery.isError ? (
                <p className="text-xs text-rose-600">Unable to load report catalog.</p>
              ) : (
                catalogQuery.data?.map((item) => {
                  const isActive = item.key === selectedKey;
                  return (
                    <button
                      key={item.key}
                      type="button"
                      onClick={() => {
                        setSelectedKey(item.key);
                        setPage(1);
                      }}
                      className={`w-full rounded-md border px-3 py-2 text-left transition-colors ${
                        isActive
                          ? "border-slate-900 bg-slate-900 text-white"
                          : "border-slate-200 bg-white text-slate-700 hover:bg-slate-50"
                      }`}
                    >
                      <div className="text-xs font-semibold">{item.title}</div>
                      <div
                        className={`mt-0.5 text-[11px] ${
                          isActive ? "text-slate-300" : "text-slate-500"
                        }`}
                      >
                        {item.description}
                      </div>
                    </button>
                  );
                })
              )}
            </CardContent>
          </Card>
        </div>

        <div className="space-y-4 lg:col-span-9">
          <Card>
            <CardHeader>
              <CardTitle className="flex items-center gap-2">
                <Filter className="h-4 w-4 text-slate-600" />
                {activeCatalogItem?.title ?? "Report Filters"}
              </CardTitle>
            </CardHeader>
            <CardContent>
              <form onSubmit={handleApplyFilters} className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
                <div>
                  <label className="mb-1 block text-xs font-medium text-slate-600">From Date</label>
                  <Input
                    type="date"
                    aria-label="From Date"
                    value={fromDate}
                    onChange={(e) => setFromDate(e.target.value)}
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-medium text-slate-600">To Date</label>
                  <Input
                    type="date"
                    aria-label="To Date"
                    value={toDate}
                    onChange={(e) => setToDate(e.target.value)}
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-medium text-slate-600">Status</label>
                  <Input
                    placeholder="e.g. Approved"
                    aria-label="Status Filter"
                    value={status}
                    onChange={(e) => setStatus(e.target.value)}
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-medium text-slate-600">Search</label>
                  <div className="relative">
                    <Search className="pointer-events-none absolute top-2.5 left-2.5 h-3.5 w-3.5 text-slate-400" />
                    <Input
                      className="pl-8"
                      placeholder="Reference, name..."
                      aria-label="Report Search"
                      value={search}
                      onChange={(e) => setSearch(e.target.value)}
                    />
                  </div>
                </div>
                <div className="flex items-end gap-2">
                  <Button type="submit" size="sm" className="w-full">
                    Apply
                  </Button>
                  <Button type="button" size="sm" variant="secondary" onClick={handleClearFilters}>
                    Reset
                  </Button>
                </div>
              </form>
            </CardContent>
          </Card>

          {reportQuery.isLoading ? (
            <LoadingState message="Querying operational dataset..." />
          ) : reportQuery.isError ? (
            <ErrorBanner
              message={
                reportQuery.error instanceof Error
                  ? reportQuery.error.message
                  : "Unable to load selected report."
              }
              onRetry={() => void reportQuery.refetch()}
            />
          ) : reportQuery.data && reportQuery.data.rows.length === 0 ? (
            <EmptyState
              title="No matching rows"
              description="Adjust your date range, status, or search filter and try again."
            />
          ) : reportQuery.data ? (
            <Card>
              <CardHeader className="flex flex-row items-center justify-between">
                <CardTitle>{reportQuery.data.title}</CardTitle>
                <span className="text-xs text-slate-500">
                  {reportQuery.data.totalCount} total records
                </span>
              </CardHeader>
              <CardContent>
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-xs">
                    <thead>
                      <tr className="border-b border-slate-200 bg-slate-50 text-slate-600">
                        {reportQuery.data.columns.map((column) => (
                          <th key={column} className="whitespace-nowrap px-3 py-2 font-semibold">
                            {column}
                          </th>
                        ))}
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100">
                      {reportQuery.data.rows.map((row, rowIndex) => (
                        <tr key={rowIndex} className="hover:bg-slate-50">
                          {row.map((cell, cellIndex) => (
                            <td
                              key={cellIndex}
                              className="whitespace-nowrap px-3 py-2 text-slate-800"
                            >
                              {cell}
                            </td>
                          ))}
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>

                <div className="mt-4 flex items-center justify-between border-t border-slate-100 pt-3 text-xs text-slate-600">
                  <span>
                    Page {reportQuery.data.page} of {Math.max(1, reportQuery.data.totalPages)}
                  </span>
                  <div className="flex gap-2">
                    <Button
                      type="button"
                      variant="secondary"
                      size="sm"
                      disabled={page <= 1}
                      onClick={() => setPage((p) => Math.max(1, p - 1))}
                    >
                      Previous
                    </Button>
                    <Button
                      type="button"
                      variant="secondary"
                      size="sm"
                      disabled={page >= reportQuery.data.totalPages}
                      onClick={() => setPage((p) => p + 1)}
                    >
                      Next
                    </Button>
                  </div>
                </div>
              </CardContent>
            </Card>
          ) : null}
        </div>
      </div>
    </div>
  );
}
