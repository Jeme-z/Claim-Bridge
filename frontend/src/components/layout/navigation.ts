import {
  Activity,
  BarChart3,
  Briefcase,
  CheckSquare,
  FileCheck2,
  FileSpreadsheet,
  FolderKanban,
  Headphones,
  LayoutDashboard,
  Shield,
  ShieldCheck,
  Users,
  UserCog,
  type LucideIcon,
} from "lucide-react";
import { Permissions } from "@/lib/permissions";

export interface NavItem {
  label: string;
  to: string;
  icon: LucideIcon;
  permission?: string;
}

export interface NavSection {
  title: string;
  items: NavItem[];
}

export const NAV_SECTIONS: NavSection[] = [
  {
    title: "Workspace",
    items: [
      { label: "Dashboard", to: "/", icon: LayoutDashboard },
      { label: "Customers", to: "/customers", icon: Users, permission: Permissions.CustomersRead },
      { label: "Policies", to: "/policies", icon: FileSpreadsheet, permission: Permissions.PoliciesRead },
      { label: "Claims", to: "/claims", icon: FolderKanban, permission: Permissions.ClaimsRead },
      { label: "Document Verification", to: "/documents", icon: FileCheck2, permission: Permissions.DocumentsRead },
      { label: "Operational Cases", to: "/cases", icon: Briefcase, permission: Permissions.CasesRead },
      { label: "Approvals", to: "/approvals", icon: CheckSquare, permission: Permissions.ClaimsApprove },
      { label: "Customer Support", to: "/support", icon: Headphones, permission: Permissions.SupportRead },
    ],
  },
  {
    title: "Governance & MIS",
    items: [
      { label: "Audit Logs", to: "/audit", icon: ShieldCheck, permission: Permissions.AuditRead },
      { label: "MIS & Reports", to: "/reports", icon: BarChart3, permission: Permissions.ReportsRead },
    ],
  },
  {
    title: "Administration",
    items: [
      { label: "Employees & Roles", to: "/admin/users", icon: UserCog, permission: Permissions.UsersManage },
      { label: "Account & Sessions", to: "/account", icon: Shield },
      { label: "System Health", to: "/system-health", icon: Activity },
    ],
  },
];
