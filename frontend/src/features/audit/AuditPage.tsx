import { useQuery } from "@tanstack/react-query";
import { Info, Search } from "lucide-react";
import { useState } from "react";
import { DataTable, type DataColumn } from "@/components/shared/DataTable";
import { ErrorBanner } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Badge } from "@/components/ui/badge";
import { Input } from "@/components/ui/input";
import type { PagedResult } from "@/features/customers/customerTypes";
import { apiRequest } from "@/lib/api";

interface AuditLogItem {
  id: number;
  userId: number | null;
  userEmail: string | null;
  actorName: string | null;
  action: string;
  entityType: string;
  entityId: string;
  oldValuesJson: string | null;
  newValuesJson: string | null;
  ipAddress: string | null;
  correlationId: string | null;
  occurredAt: string;
}

interface DocumentAccessAuditItem {
  id: number;
  documentId: number;
  documentFileName: string;
  claimId: number | null;
  claimNumber: string | null;
  accessedByUserId: number;
  accessedByName: string;
  accessType: string;
  ipAddress: string | null;
  accessedAt: string;
}

interface ClaimStatusAuditItem {
  id: number;
  claimId: number;
  claimNumber: string;
  fromStatus: string;
  toStatus: string;
  changedByUserId: number;
  changedByName: string;
  reason: string | null;
  changedAt: string;
}

type AuditTab = "logs" | "documents" | "claims";

export function AuditPage() {
  const [activeTab, setActiveTab] = useState<AuditTab>("logs");
  const [search, setSearch] = useState("");
  const [entityType, setEntityType] = useState("");
  const [accessType, setAccessType] = useState("");
  const [page, setPage] = useState(1);

  const logsParams = new URLSearchParams({ page: String(page), pageSize: "15" });
  if (search.trim()) logsParams.set("search", search.trim());
  if (entityType) logsParams.set("entityType", entityType);

  const docsParams = new URLSearchParams({ page: String(page), pageSize: "15" });
  if (search.trim()) docsParams.set("search", search.trim());
  if (accessType) docsParams.set("accessType", accessType);

  const claimsParams = new URLSearchParams({ page: String(page), pageSize: "15" });
  if (search.trim()) claimsParams.set("search", search.trim());

  const logsQuery = useQuery({
    queryKey: ["audit-logs", search, entityType, page],
    queryFn: () => apiRequest<PagedResult<AuditLogItem>>(`/api/audit/logs?${logsParams}`),
    enabled: activeTab === "logs",
  });

  const docAccessQuery = useQuery({
    queryKey: ["audit-doc-access", search, accessType, page],
    queryFn: () =>
      apiRequest<PagedResult<DocumentAccessAuditItem>>(`/api/audit/document-access?${docsParams}`),
    enabled: activeTab === "documents",
  });

  const claimHistoryQuery = useQuery({
    queryKey: ["audit-claim-history", search, page],
    queryFn: () =>
      apiRequest<PagedResult<ClaimStatusAuditItem>>(`/api/audit/claim-history?${claimsParams}`),
    enabled: activeTab === "claims",
  });

  const logColumns: DataColumn<AuditLogItem>[] = [
    {
      key: "time",
      header: "Occurred (UTC)",
      render: (a) => (
        <span className="text-xs text-slate-600 tabular-nums">
          {new Date(a.occurredAt).toLocaleString()}
        </span>
      ),
    },
    {
      key: "actor",
      header: "Employee",
      render: (a) => (
        <div className="text-xs">
          <p className="font-medium text-slate-900">{a.actorName || a.userEmail || "System"}</p>
          {a.ipAddress && <p className="text-slate-500">{a.ipAddress}</p>}
        </div>
      ),
    },
    {
      key: "action",
      header: "Action",
      render: (a) => <Badge variant="info">{a.action}</Badge>,
    },
    {
      key: "entity",
      header: "Target Record",
      render: (a) => (
        <span className="font-mono text-xs text-slate-700">
          {a.entityType} #{a.entityId}
        </span>
      ),
    },
    {
      key: "changes",
      header: "Recorded Details",
      render: (a) => (
        <span className="block max-w-md truncate font-mono text-[11px] text-slate-600">
          {a.newValuesJson || a.oldValuesJson || "—"}
        </span>
      ),
    },
  ];

  const docColumns: DataColumn<DocumentAccessAuditItem>[] = [
    {
      key: "time",
      header: "Accessed (UTC)",
      render: (d) => (
        <span className="text-xs text-slate-600 tabular-nums">
          {new Date(d.accessedAt).toLocaleString()}
        </span>
      ),
    },
    {
      key: "user",
      header: "Employee",
      render: (d) => <span className="text-xs font-medium text-slate-900">{d.accessedByName}</span>,
    },
    {
      key: "type",
      header: "Access Type",
      render: (d) => <StatusBadge status={d.accessType} />,
    },
    {
      key: "doc",
      header: "Document & Claim",
      render: (d) => (
        <div className="text-xs">
          <p className="font-medium text-slate-800">{d.documentFileName}</p>
          <p className="font-mono text-slate-500">{d.claimNumber || `Doc #${d.documentId}`}</p>
        </div>
      ),
    },
    {
      key: "ip",
      header: "IP Address",
      render: (d) => <span className="text-xs text-slate-500">{d.ipAddress || "—"}</span>,
    },
  ];

  const claimColumns: DataColumn<ClaimStatusAuditItem>[] = [
    {
      key: "time",
      header: "Changed (UTC)",
      render: (c) => (
        <span className="text-xs text-slate-600 tabular-nums">
          {new Date(c.changedAt).toLocaleString()}
        </span>
      ),
    },
    {
      key: "claim",
      header: "Claim Ref",
      render: (c) => <span className="font-mono text-xs font-semibold">{c.claimNumber}</span>,
    },
    {
      key: "transition",
      header: "Transition",
      render: (c) => (
        <div className="flex items-center gap-1.5">
          <StatusBadge status={c.fromStatus} />
          <span className="text-xs text-slate-400">→</span>
          <StatusBadge status={c.toStatus} />
        </div>
      ),
    },
    {
      key: "actor",
      header: "Changed By",
      render: (c) => <span className="text-xs font-medium text-slate-800">{c.changedByName}</span>,
    },
    {
      key: "reason",
      header: "Reason",
      render: (c) => <span className="text-xs text-slate-600">{c.reason || "—"}</span>,
    },
  ];

  const switchTab = (tab: AuditTab) => {
    setActiveTab(tab);
    setPage(1);
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title="Compliance & Audit Explorer"
        description="Immutable operational audit trail covering user actions, claim transitions, approvals, and protected document access."
        badgeText="Read-Only Append-Only"
      />

      <div className="flex items-start gap-2.5 rounded-md border border-blue-200 bg-blue-50/70 px-4 py-3 text-xs text-blue-950">
        <Info className="mt-0.5 h-4 w-4 shrink-0 text-blue-700" />
        <p>
          <strong>Operational Audit Simulation:</strong> Records displayed here are protected against modification or deletion at both the API and EF Core persistence layers for ABC Assurance Services Pvt. Ltd. (demonstration of operational audit practices, not regulatory certification).
        </p>
      </div>

      {/* Tabs */}
      <div className="flex gap-2 border-b border-slate-200">
        {(
          [
            ["logs", "Activity Audit Logs"],
            ["documents", "Document Access Trail"],
            ["claims", "Claim Status History"],
          ] as const
        ).map(([tabKey, label]) => (
          <button
            key={tabKey}
            type="button"
            onClick={() => switchTab(tabKey)}
            className={`border-b-2 px-4 py-2 text-sm font-medium transition-colors ${
              activeTab === tabKey
                ? "border-slate-900 text-slate-900"
                : "border-transparent text-slate-500 hover:text-slate-800"
            }`}
          >
            {label}
          </button>
        ))}
      </div>

      {/* Filters */}
      <div className="flex flex-col gap-3 rounded-md border border-slate-200 bg-white p-3 sm:flex-row sm:items-center">
        <div className="relative flex-1">
          <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
          <Input
            aria-label="Search audit records"
            placeholder="Search by actor, action, record ID, file name, or claim ref..."
            className="pl-9"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
          />
        </div>
        {activeTab === "logs" && (
          <select
            aria-label="Filter by entity type"
            className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm"
            value={entityType}
            onChange={(e) => {
              setEntityType(e.target.value);
              setPage(1);
            }}
          >
            <option value="">All Entities</option>
            <option value="User">User</option>
            <option value="Customer">Customer</option>
            <option value="InsurancePolicy">InsurancePolicy</option>
            <option value="Claim">Claim</option>
            <option value="ClaimDocument">ClaimDocument</option>
            <option value="OperationalCase">OperationalCase</option>
            <option value="SupportTicket">SupportTicket</option>
            <option value="SystemSetting">SystemSetting</option>
          </select>
        )}
        {activeTab === "documents" && (
          <select
            aria-label="Filter by document access type"
            className="h-9 rounded-md border border-slate-300 bg-white px-3 text-sm"
            value={accessType}
            onChange={(e) => {
              setAccessType(e.target.value);
              setPage(1);
            }}
          >
            <option value="">All Access Types</option>
            <option value="Upload">Upload</option>
            <option value="Download">Download</option>
            <option value="StatusChange">Status Change</option>
          </select>
        )}
      </div>

      {activeTab === "logs" && (
        <>
          {logsQuery.isError && <ErrorBanner message="Failed to load audit logs." />}
          <DataTable
            columns={logColumns}
            data={logsQuery.data?.items ?? []}
            rowKey={(a) => a.id}
            isLoading={logsQuery.isLoading}
            emptyTitle="No audit events match your filter"
            emptyDescription="Operational events are recorded automatically as employees work."
            page={logsQuery.data?.page}
            totalPages={logsQuery.data?.totalPages}
            onPageChange={setPage}
          />
        </>
      )}

      {activeTab === "documents" && (
        <>
          {docAccessQuery.isError && <ErrorBanner message="Failed to load document access logs." />}
          <DataTable
            columns={docColumns}
            data={docAccessQuery.data?.items ?? []}
            rowKey={(d) => d.id}
            isLoading={docAccessQuery.isLoading}
            emptyTitle="No document access events"
            emptyDescription="Document uploads, downloads, and verifications are logged automatically."
            page={docAccessQuery.data?.page}
            totalPages={docAccessQuery.data?.totalPages}
            onPageChange={setPage}
          />
        </>
      )}

      {activeTab === "claims" && (
        <>
          {claimHistoryQuery.isError && <ErrorBanner message="Failed to load claim status history." />}
          <DataTable
            columns={claimColumns}
            data={claimHistoryQuery.data?.items ?? []}
            rowKey={(c) => c.id}
            isLoading={claimHistoryQuery.isLoading}
            emptyTitle="No claim transitions recorded"
            emptyDescription="Claim status progressions will appear here."
            page={claimHistoryQuery.data?.page}
            totalPages={claimHistoryQuery.data?.totalPages}
            onPageChange={setPage}
          />
        </>
      )}
    </div>
  );
}
