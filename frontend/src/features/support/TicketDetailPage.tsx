import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, MessageCircle } from "lucide-react";
import React, { useState } from "react";
import { Link, useParams } from "react-router-dom";
import { ErrorBanner, LoadingState } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Label } from "@/components/ui/input";
import { useAuth } from "@/features/auth/AuthContext";
import type { AssigneeOption } from "@/features/claims/claimTypes";
import { apiRequest } from "@/lib/api";
import { formatDate } from "@/lib/formatters";
import { Permissions } from "@/lib/permissions";
import type { SupportTicketDetail, TicketSenderType, TicketStatus } from "./supportTypes";

export function TicketDetailPage() {
  const { id } = useParams<{ id: string }>();
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canWrite = hasPermission(Permissions.SupportWrite);

  const [assigneeId, setAssigneeId] = useState("");
  const [selectedStatus, setSelectedStatus] = useState<TicketStatus | "">("");
  const [resolutionNotes, setResolutionNotes] = useState("");
  const [senderType, setSenderType] = useState<TicketSenderType>("Employee");
  const [isInternal, setIsInternal] = useState(false);
  const [messageBody, setMessageBody] = useState("");
  const [actionError, setActionError] = useState<string | null>(null);

  const ticketQuery = useQuery({
    queryKey: ["support-ticket", id],
    queryFn: () => apiRequest<SupportTicketDetail>(`/api/support/tickets/${id}`),
    enabled: Boolean(id),
  });

  const assigneesQuery = useQuery({
    queryKey: ["support-assignees"],
    queryFn: () => apiRequest<AssigneeOption[]>("/api/support/assignees"),
    enabled: canWrite,
  });

  const refreshTicket = async (updated: SupportTicketDetail) => {
    queryClient.setQueryData(["support-ticket", id], updated);
    await queryClient.invalidateQueries({ queryKey: ["support-tickets"] });
    setActionError(null);
  };

  const assignMutation = useMutation({
    mutationFn: (payload: { assignedToUserId: number | null; rowVersion: string }) =>
      apiRequest<SupportTicketDetail>(`/api/support/tickets/${id}/assign`, {
        method: "PATCH",
        body: JSON.stringify(payload),
      }),
    onSuccess: refreshTicket,
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to assign ticket."),
  });

  const statusMutation = useMutation({
    mutationFn: (payload: { status: TicketStatus; resolutionNotes?: string; rowVersion: string }) =>
      apiRequest<SupportTicketDetail>(`/api/support/tickets/${id}/status`, {
        method: "PATCH",
        body: JSON.stringify(payload),
      }),
    onSuccess: refreshTicket,
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to update status."),
  });

  const messageMutation = useMutation({
    mutationFn: (payload: { senderType: TicketSenderType; isInternal: boolean; messageBody: string }) =>
      apiRequest<SupportTicketDetail>(`/api/support/tickets/${id}/messages`, {
        method: "POST",
        body: JSON.stringify(payload),
      }),
    onSuccess: async (updated) => {
      setMessageBody("");
      await refreshTicket(updated);
    },
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to post message."),
  });

  if (ticketQuery.isLoading) {
    return <LoadingState message="Loading support ticket..." />;
  }

  if (ticketQuery.isError || !ticketQuery.data) {
    return (
      <ErrorBanner
        message={ticketQuery.error instanceof Error ? ticketQuery.error.message : "Ticket not found."}
      />
    );
  }

  const ticket = ticketQuery.data;
  const effectiveAssignee =
    assigneeId !== "" ? assigneeId : ticket.assignedToUserId ? String(ticket.assignedToUserId) : "";
  const effectiveStatus = selectedStatus || ticket.status;

  const handleMessageSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!messageBody.trim()) return;
    messageMutation.mutate({
      senderType,
      isInternal: senderType === "CustomerSimulated" ? false : isInternal,
      messageBody: messageBody.trim(),
    });
  };

  return (
    <div className="space-y-6">
      <div className="flex items-center gap-2 text-xs text-slate-600">
        <Link to="/support" className="inline-flex items-center gap-1 hover:text-slate-900">
          <ArrowLeft className="h-3.5 w-3.5" />
          Back to Support Desk
        </Link>
      </div>

      <PageHeader
        title={`${ticket.ticketNumber} — ${ticket.subject}`}
        description={`${ticket.category} • Customer: ${ticket.customerName} (${ticket.customerCode})${
          ticket.claimNumber ? ` • Claim: ${ticket.claimNumber}` : ""
        }`}
        badgeText={ticket.status}
      />

      {actionError && <ErrorBanner message={actionError} />}

      <div className="grid gap-6 lg:grid-cols-3">
        <div className="space-y-6 lg:col-span-2">
          <Card>
            <CardHeader>
              <CardTitle>Inquiry &amp; Resolution Summary</CardTitle>
            </CardHeader>
            <CardContent className="space-y-3 text-sm">
              <div className="flex flex-wrap items-center gap-2 text-xs">
                <StatusBadge status={ticket.priority} />
                <StatusBadge status={ticket.status} />
                <span className="text-slate-500">Opened {formatDate(ticket.createdAt)}</span>
                {ticket.resolvedAt && (
                  <span className="text-emerald-700">Resolved {formatDate(ticket.resolvedAt)}</span>
                )}
              </div>
              <p className="whitespace-pre-wrap text-slate-800">{ticket.description}</p>
              {ticket.resolutionNotes && (
                <div className="rounded border border-emerald-200 bg-emerald-50 p-3 text-xs text-emerald-950">
                  <p className="font-semibold">Resolution Notes</p>
                  <p className="mt-1">{ticket.resolutionNotes}</p>
                </div>
              )}
            </CardContent>
          </Card>

          {/* Communication & Internal Notes Thread */}
          <Card>
            <CardHeader>
              <CardTitle className="flex items-center gap-2">
                <MessageCircle className="h-4 w-4 text-slate-500" />
                Communication History ({ticket.messages.length})
              </CardTitle>
            </CardHeader>
            <CardContent className="space-y-4">
              <div className="space-y-2.5">
                {ticket.messages.length === 0 ? (
                  <p className="text-xs text-slate-500">No messages posted yet.</p>
                ) : (
                  ticket.messages.map((msg) => (
                    <div
                      key={msg.id}
                      className={`rounded border px-3.5 py-2.5 text-xs ${
                        msg.isInternal
                          ? "border-amber-200 bg-amber-50/60"
                          : msg.senderType === "CustomerSimulated"
                            ? "border-blue-200 bg-blue-50/50"
                            : "border-slate-200 bg-slate-50"
                      }`}
                    >
                      <div className="flex items-center justify-between">
                        <div className="flex items-center gap-2">
                          <span className="font-semibold text-slate-900">{msg.authorName}</span>
                          {msg.isInternal ? (
                            <Badge variant="warning">Internal Note</Badge>
                          ) : msg.senderType === "CustomerSimulated" ? (
                            <Badge variant="info">Customer Reply</Badge>
                          ) : (
                            <Badge variant="default">Customer-Facing Reply</Badge>
                          )}
                        </div>
                        <span className="text-slate-500 tabular-nums">
                          {new Date(msg.createdAt).toLocaleString()}
                        </span>
                      </div>
                      <p className="mt-1.5 whitespace-pre-wrap text-slate-800">{msg.messageBody}</p>
                    </div>
                  ))
                )}
              </div>

              {canWrite && (
                <form onSubmit={handleMessageSubmit} className="space-y-3 border-t border-slate-100 pt-4">
                  <div className="flex flex-wrap items-center gap-4 text-xs">
                    <select
                      aria-label="Message sender type"
                      className="h-8 rounded-md border border-slate-300 bg-white px-2.5 text-xs"
                      value={senderType}
                      onChange={(e) => {
                        const next = e.target.value as TicketSenderType;
                        setSenderType(next);
                        if (next === "CustomerSimulated") setIsInternal(false);
                      }}
                    >
                      <option value="Employee">Employee Message</option>
                      <option value="CustomerSimulated">Simulated Customer Reply</option>
                    </select>
                    {senderType === "Employee" && (
                      <label className="inline-flex items-center gap-1.5 text-slate-700">
                        <input
                          type="checkbox"
                          checked={isInternal}
                          onChange={(e) => setIsInternal(e.target.checked)}
                        />
                        Internal staff note only (hidden from customer)
                      </label>
                    )}
                  </div>
                  <textarea
                    rows={3}
                    className="w-full rounded-md border border-slate-300 px-3 py-2 text-sm"
                    placeholder="Write response or internal staff note..."
                    value={messageBody}
                    onChange={(e) => setMessageBody(e.target.value)}
                  />
                  <div className="flex justify-end">
                    <Button type="submit" size="sm" disabled={messageMutation.isPending}>
                      Send Message
                    </Button>
                  </div>
                </form>
              )}
            </CardContent>
          </Card>
        </div>

        {/* Assignment & Status Panels */}
        {canWrite && (
          <div className="space-y-4">
            <Card>
              <CardHeader>
                <CardTitle>Ticket Assignment</CardTitle>
              </CardHeader>
              <CardContent className="space-y-2">
                <select
                  aria-label="Assign support agent"
                  className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                  value={effectiveAssignee}
                  onChange={(e) => setAssigneeId(e.target.value)}
                >
                  <option value="">Unassigned</option>
                  {(assigneesQuery.data ?? []).map((emp) => (
                    <option key={emp.id} value={emp.id}>
                      {emp.fullName} ({emp.jobTitle})
                    </option>
                  ))}
                </select>
                <Button
                  variant="secondary"
                  size="sm"
                  className="w-full"
                  disabled={assignMutation.isPending}
                  onClick={() =>
                    assignMutation.mutate({
                      assignedToUserId: effectiveAssignee ? Number(effectiveAssignee) : null,
                      rowVersion: ticket.rowVersion,
                    })
                  }
                >
                  Save Assignee
                </Button>
              </CardContent>
            </Card>

            <Card>
              <CardHeader>
                <CardTitle>Lifecycle &amp; Resolution</CardTitle>
              </CardHeader>
              <CardContent className="space-y-2.5">
                <div className="space-y-1">
                  <Label htmlFor="tkt-status-select">Status</Label>
                  <select
                    id="tkt-status-select"
                    className="h-9 w-full rounded-md border border-slate-300 bg-white px-2.5 text-sm"
                    value={effectiveStatus}
                    onChange={(e) => setSelectedStatus(e.target.value as TicketStatus)}
                  >
                    <option value="New">New</option>
                    <option value="Assigned">Assigned</option>
                    <option value="InProgress">In Progress</option>
                    <option value="WaitingOnCustomer">Waiting On Customer</option>
                    <option value="Resolved">Resolved</option>
                    <option value="Closed">Closed</option>
                  </select>
                </div>
                <div className="space-y-1">
                  <Label htmlFor="tkt-resolution">Resolution Notes</Label>
                  <textarea
                    id="tkt-resolution"
                    rows={3}
                    className="w-full rounded-md border border-slate-300 px-2.5 py-1.5 text-xs"
                    placeholder="Required when marking Resolved or Closed"
                    value={resolutionNotes || ticket.resolutionNotes || ""}
                    onChange={(e) => setResolutionNotes(e.target.value)}
                  />
                </div>
                <Button
                  size="sm"
                  className="w-full"
                  disabled={statusMutation.isPending}
                  onClick={() =>
                    statusMutation.mutate({
                      status: effectiveStatus,
                      resolutionNotes:
                        (resolutionNotes || ticket.resolutionNotes || "").trim() || undefined,
                      rowVersion: ticket.rowVersion,
                    })
                  }
                >
                  Update Ticket Status
                </Button>
              </CardContent>
            </Card>
          </div>
        )}
      </div>
    </div>
  );
}
