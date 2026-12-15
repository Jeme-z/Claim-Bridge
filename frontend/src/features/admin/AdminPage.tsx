import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Plus, Search, ShieldOff, X } from "lucide-react";
import React, { useState } from "react";
import { DataTable, type DataColumn } from "@/components/shared/DataTable";
import { ErrorBanner } from "@/components/shared/FeedbackStates";
import { PageHeader } from "@/components/shared/PageHeader";
import { StatusBadge } from "@/components/shared/StatusBadge";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input, Label } from "@/components/ui/input";
import { useAuth } from "@/features/auth/AuthContext";
import { apiRequest } from "@/lib/api";
import { Permissions } from "@/lib/permissions";

interface DepartmentItem {
  id: number;
  code: string;
  name: string;
  description: string | null;
  isActive: boolean;
}

interface EmployeeItem {
  id: number;
  employeeCode: string;
  fullName: string;
  email: string;
  jobTitle: string;
  departmentId: number | null;
  departmentName: string | null;
  isActive: boolean;
  roles: string[];
}

interface RoleItem {
  id: number;
  name: string;
  description: string | null;
  permissions: string[];
}

interface SystemSettingItem {
  key: string;
  value: string;
  description: string | null;
  updatedAt: string;
}

type AdminTab = "employees" | "departments" | "roles" | "settings";

export function AdminPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();

  const canManageRoles = hasPermission(Permissions.RolesManage);
  const canManageDepts = hasPermission(Permissions.DepartmentsManage);
  const canManageSettings = hasPermission(Permissions.AdminSettings);

  const [tab, setTab] = useState<AdminTab>("employees");
  const [search, setSearch] = useState("");
  const [showCreateUser, setShowCreateUser] = useState(false);
  const [empCode, setEmpCode] = useState("");
  const [empName, setEmpName] = useState("");
  const [empEmail, setEmpEmail] = useState("");
  const [empPassword, setEmpPassword] = useState("");
  const [empTitle, setEmpTitle] = useState("");
  const [empDeptId, setEmpDeptId] = useState("");
  const [empRole, setEmpRole] = useState("ClaimsExecutive");
  const [deptCode, setDeptCode] = useState("");
  const [deptName, setDeptName] = useState("");
  const [editingSettingKey, setEditingSettingKey] = useState<string | null>(null);
  const [editingSettingVal, setEditingSettingVal] = useState("");
  const [actionError, setActionError] = useState<string | null>(null);

  const usersQuery = useQuery({
    queryKey: ["admin-users", search],
    queryFn: () =>
      apiRequest<EmployeeItem[]>(
        `/api/users${search.trim() ? `?search=${encodeURIComponent(search.trim())}` : ""}`
      ),
  });

  const deptsQuery = useQuery({
    queryKey: ["admin-departments"],
    queryFn: () => apiRequest<DepartmentItem[]>("/api/departments"),
  });

  const rolesQuery = useQuery({
    queryKey: ["admin-roles"],
    queryFn: () => apiRequest<RoleItem[]>("/api/roles"),
    enabled: canManageRoles && (tab === "roles" || showCreateUser),
  });

  const settingsQuery = useQuery({
    queryKey: ["admin-settings"],
    queryFn: () => apiRequest<SystemSettingItem[]>("/api/admin/settings"),
    enabled: canManageSettings && tab === "settings",
  });

  const createEmployeeMutation = useMutation({
    mutationFn: () =>
      apiRequest<EmployeeItem>("/api/users", {
        method: "POST",
        body: JSON.stringify({
          employeeCode: empCode,
          fullName: empName,
          email: empEmail,
          password: empPassword,
          jobTitle: empTitle,
          departmentId: empDeptId ? Number(empDeptId) : null,
          roles: [empRole],
        }),
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["admin-users"] });
      setEmpCode("");
      setEmpName("");
      setEmpEmail("");
      setEmpPassword("");
      setEmpTitle("");
      setShowCreateUser(false);
      setActionError(null);
    },
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to create employee."),
  });

  const toggleStatusMutation = useMutation({
    mutationFn: (payload: { id: number; isActive: boolean }) =>
      apiRequest<EmployeeItem>(`/api/users/${payload.id}/status`, {
        method: "PATCH",
        body: JSON.stringify({ isActive: payload.isActive }),
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["admin-users"] }),
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to update status."),
  });

  const revokeSessionsMutation = useMutation({
    mutationFn: (id: number) => apiRequest<void>(`/api/users/${id}/revoke-sessions`, { method: "POST" }),
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to revoke sessions."),
  });

  const createDeptMutation = useMutation({
    mutationFn: () =>
      apiRequest<DepartmentItem>("/api/departments", {
        method: "POST",
        body: JSON.stringify({ code: deptCode, name: deptName, description: null }),
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["admin-departments"] });
      setDeptCode("");
      setDeptName("");
      setActionError(null);
    },
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to create department."),
  });

  const updateSettingMutation = useMutation({
    mutationFn: (payload: { key: string; value: string }) =>
      apiRequest<SystemSettingItem>(`/api/admin/settings/${encodeURIComponent(payload.key)}`, {
        method: "PUT",
        body: JSON.stringify({ value: payload.value }),
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["admin-settings"] });
      setEditingSettingKey(null);
      setActionError(null);
    },
    onError: (err) => setActionError(err instanceof Error ? err.message : "Failed to update setting."),
  });

  const employeeColumns: DataColumn<EmployeeItem>[] = [
    {
      key: "emp",
      header: "Employee",
      render: (u) => (
        <div>
          <p className="font-medium text-slate-900">
            {u.fullName} <span className="font-mono text-xs text-slate-500">({u.employeeCode})</span>
          </p>
          <p className="text-xs text-slate-500">{u.email}</p>
        </div>
      ),
    },
    {
      key: "dept",
      header: "Role & Department",
      render: (u) => (
        <div className="text-xs">
          <p className="font-medium text-slate-800">{u.roles.join(", ")}</p>
          <p className="text-slate-500">{u.departmentName || "—"}</p>
        </div>
      ),
    },
    {
      key: "status",
      header: "Status",
      render: (u) => <StatusBadge status={u.isActive ? "Active" : "Inactive"} />,
    },
    {
      key: "actions",
      header: "Actions",
      align: "right",
      render: (u) => (
        <div className="flex justify-end gap-2">
          <Button
            size="sm"
            variant="secondary"
            onClick={() => toggleStatusMutation.mutate({ id: u.id, isActive: !u.isActive })}
          >
            {u.isActive ? "Deactivate" : "Activate"}
          </Button>
          <Button
            size="sm"
            variant="ghost"
            title="Revoke all active JWT refresh sessions"
            onClick={() => revokeSessionsMutation.mutate(u.id)}
          >
            <ShieldOff className="h-3.5 w-3.5" />
          </Button>
        </div>
      ),
    },
  ];

  const handleCreateEmployee = (e: React.FormEvent) => {
    e.preventDefault();
    setActionError(null);
    createEmployeeMutation.mutate();
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title="System Administration"
        description="Manage ABC Assurance Services employee accounts, departments, RBAC roles, and platform settings."
        actions={
          tab === "employees" && (
            <Button onClick={() => setShowCreateUser((prev) => !prev)}>
              {showCreateUser ? <X className="h-4 w-4" /> : <Plus className="h-4 w-4" />}
              {showCreateUser ? "Close Form" : "New Employee"}
            </Button>
          )
        }
      />

      {actionError && <ErrorBanner message={actionError} />}

      <div className="flex gap-2 border-b border-slate-200">
        <button
          type="button"
          onClick={() => setTab("employees")}
          className={`border-b-2 px-4 py-2 text-sm font-medium ${
            tab === "employees" ? "border-slate-900 text-slate-900" : "border-transparent text-slate-500"
          }`}
        >
          Employees
        </button>
        <button
          type="button"
          onClick={() => setTab("departments")}
          className={`border-b-2 px-4 py-2 text-sm font-medium ${
            tab === "departments" ? "border-slate-900 text-slate-900" : "border-transparent text-slate-500"
          }`}
        >
          Departments
        </button>
        {canManageRoles && (
          <button
            type="button"
            onClick={() => setTab("roles")}
            className={`border-b-2 px-4 py-2 text-sm font-medium ${
              tab === "roles" ? "border-slate-900 text-slate-900" : "border-transparent text-slate-500"
            }`}
          >
            Roles &amp; Permissions
          </button>
        )}
        {canManageSettings && (
          <button
            type="button"
            onClick={() => setTab("settings")}
            className={`border-b-2 px-4 py-2 text-sm font-medium ${
              tab === "settings" ? "border-slate-900 text-slate-900" : "border-transparent text-slate-500"
            }`}
          >
            System Settings
          </button>
        )}
      </div>

      {tab === "employees" && (
        <div className="space-y-4">
          {showCreateUser && (
            <Card>
              <CardHeader>
                <CardTitle>Provision Employee Account</CardTitle>
              </CardHeader>
              <CardContent>
                <form onSubmit={handleCreateEmployee} className="grid gap-3 sm:grid-cols-3">
                  <div className="space-y-1">
                    <Label htmlFor="emp-code">Employee Code</Label>
                    <Input id="emp-code" placeholder="EMP-1020" value={empCode} onChange={(e) => setEmpCode(e.target.value)} required />
                  </div>
                  <div className="space-y-1">
                    <Label htmlFor="emp-name">Full Name</Label>
                    <Input id="emp-name" placeholder="Kiran Verma" value={empName} onChange={(e) => setEmpName(e.target.value)} required />
                  </div>
                  <div className="space-y-1">
                    <Label htmlFor="emp-email">Corporate Email</Label>
                    <Input id="emp-email" type="email" value={empEmail} onChange={(e) => setEmpEmail(e.target.value)} required />
                  </div>
                  <div className="space-y-1">
                    <Label htmlFor="emp-pwd">Temporary Password (10+ chars)</Label>
                    <Input id="emp-pwd" type="password" value={empPassword} onChange={(e) => setEmpPassword(e.target.value)} required />
                  </div>
                  <div className="space-y-1">
                    <Label htmlFor="emp-title">Job Title</Label>
                    <Input id="emp-title" placeholder="Claims Executive" value={empTitle} onChange={(e) => setEmpTitle(e.target.value)} required />
                  </div>
                  <div className="grid grid-cols-2 gap-2">
                    <div className="space-y-1">
                      <Label htmlFor="emp-dept">Department</Label>
                      <select
                        id="emp-dept"
                        className="h-9 w-full rounded-md border border-slate-300 bg-white px-2 text-xs"
                        value={empDeptId}
                        onChange={(e) => setEmpDeptId(e.target.value)}
                      >
                        <option value="">None</option>
                        {(deptsQuery.data ?? []).map((d) => (
                          <option key={d.id} value={d.id}>
                            {d.name}
                          </option>
                        ))}
                      </select>
                    </div>
                    <div className="space-y-1">
                      <Label htmlFor="emp-role">Role</Label>
                      <select
                        id="emp-role"
                        className="h-9 w-full rounded-md border border-slate-300 bg-white px-2 text-xs"
                        value={empRole}
                        onChange={(e) => setEmpRole(e.target.value)}
                      >
                        {(rolesQuery.data ?? []).map((r) => (
                          <option key={r.id} value={r.name}>
                            {r.name}
                          </option>
                        ))}
                        {!rolesQuery.data && <option value="ClaimsExecutive">ClaimsExecutive</option>}
                      </select>
                    </div>
                  </div>
                  <div className="flex justify-end sm:col-span-3">
                    <Button type="submit" disabled={createEmployeeMutation.isPending}>
                      Create Employee
                    </Button>
                  </div>
                </form>
              </CardContent>
            </Card>
          )}

          <div className="relative max-w-md">
            <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
            <Input
              aria-label="Search employees"
              placeholder="Search employees by name, code, or email..."
              className="pl-9"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>

          <DataTable
            columns={employeeColumns}
            data={usersQuery.data ?? []}
            rowKey={(u) => u.id}
            isLoading={usersQuery.isLoading}
          />
        </div>
      )}

      {tab === "departments" && (
        <div className="space-y-4">
          {canManageDepts && (
            <div className="flex flex-wrap items-end gap-3 rounded-md border border-slate-200 bg-white p-4">
              <div className="space-y-1">
                <Label htmlFor="dept-code">Code</Label>
                <Input id="dept-code" placeholder="OPS-AUD" value={deptCode} onChange={(e) => setDeptCode(e.target.value)} />
              </div>
              <div className="flex-1 space-y-1">
                <Label htmlFor="dept-name">Department Name</Label>
                <Input id="dept-name" placeholder="Internal Audit" value={deptName} onChange={(e) => setDeptName(e.target.value)} />
              </div>
              <Button
                disabled={createDeptMutation.isPending || !deptCode.trim() || !deptName.trim()}
                onClick={() => createDeptMutation.mutate()}
              >
                Add Department
              </Button>
            </div>
          )}
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {(deptsQuery.data ?? []).map((d) => (
              <Card key={d.id}>
                <CardHeader className="flex flex-row items-center justify-between">
                  <CardTitle>{d.name}</CardTitle>
                  <Badge variant="info">{d.code}</Badge>
                </CardHeader>
                <CardContent className="text-xs text-slate-600">
                  {d.description || "Operational department"}
                </CardContent>
              </Card>
            ))}
          </div>
        </div>
      )}

      {tab === "roles" && canManageRoles && (
        <div className="grid gap-4 md:grid-cols-2">
          {(rolesQuery.data ?? []).map((r) => (
            <Card key={r.id}>
              <CardHeader>
                <CardTitle>{r.name}</CardTitle>
              </CardHeader>
              <CardContent className="space-y-2">
                <p className="text-xs text-slate-600">{r.description}</p>
                <div className="flex flex-wrap gap-1">
                  {r.permissions.map((p) => (
                    <Badge key={p} variant="default">
                      {p}
                    </Badge>
                  ))}
                </div>
              </CardContent>
            </Card>
          ))}
        </div>
      )}

      {tab === "settings" && canManageSettings && (
        <div className="space-y-3">
          {(settingsQuery.data ?? []).map((s) => (
            <Card key={s.key}>
              <CardContent className="flex flex-col justify-between gap-3 py-4 sm:flex-row sm:items-center">
                <div>
                  <p className="font-mono text-xs font-semibold text-slate-900">{s.key}</p>
                  <p className="text-xs text-slate-500">{s.description}</p>
                </div>
                {editingSettingKey === s.key ? (
                  <div className="flex items-center gap-2">
                    <Input
                      value={editingSettingVal}
                      onChange={(e) => setEditingSettingVal(e.target.value)}
                      className="w-48"
                    />
                    <Button
                      size="sm"
                      onClick={() => updateSettingMutation.mutate({ key: s.key, value: editingSettingVal })}
                    >
                      Save
                    </Button>
                    <Button size="sm" variant="secondary" onClick={() => setEditingSettingKey(null)}>
                      Cancel
                    </Button>
                  </div>
                ) : (
                  <div className="flex items-center gap-3">
                    <span className="font-mono text-xs font-medium text-slate-800">{s.value}</span>
                    <Button
                      size="sm"
                      variant="secondary"
                      onClick={() => {
                        setEditingSettingKey(s.key);
                        setEditingSettingVal(s.value);
                      }}
                    >
                      Edit
                    </Button>
                  </div>
                )}
              </CardContent>
            </Card>
          ))}
        </div>
      )}
    </div>
  );
}
