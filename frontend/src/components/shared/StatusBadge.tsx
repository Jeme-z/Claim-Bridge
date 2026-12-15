import { Badge, type BadgeProps } from "@/components/ui/badge";

const STATUS_VARIANT_MAP: Record<string, BadgeProps["variant"]> = {
  active: "success",
  approved: "success",
  verified: "success",
  resolved: "success",
  connected: "success",
  healthy: "success",
  submitted: "info",
  underreview: "info",
  underverification: "info",
  inprogress: "info",
  assigned: "info",
  draft: "default",
  closed: "default",
  new: "default",
  pending: "warning",
  awaitingdocuments: "warning",
  verificationpending: "warning",
  approvalpending: "warning",
  replacementrequired: "warning",
  waitingoncustomer: "warning",
  onhold: "warning",
  degraded: "warning",
  rejected: "danger",
  cancelled: "danger",
  expired: "danger",
  suspended: "danger",
  inactive: "danger",
  revoked: "danger",
  escalated: "danger",
  unreachable: "danger",
};

export function StatusBadge({ status }: { status: string }) {
  const key = status.replace(/[^a-zA-Z]/g, "").toLowerCase();
  const variant = STATUS_VARIANT_MAP[key] ?? "default";
  return <Badge variant={variant}>{status}</Badge>;
}
