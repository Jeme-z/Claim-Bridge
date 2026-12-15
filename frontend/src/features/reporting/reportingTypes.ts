export interface ChartSeriesPoint {
  label: string;
  count: number;
  amount: number;
}

export interface MonthlyTrendPoint {
  month: string;
  submittedCount: number;
  approvedCount: number;
  rejectedCount: number;
  approvedAmount: number;
}

export interface EmployeeWorkloadItem {
  userId: number;
  employeeCode: string;
  fullName: string;
  jobTitle: string;
  openCases: number;
  escalatedCases: number;
  overdueCases: number;
  activeClaims: number;
}

export interface ManagementDashboardData {
  totalCustomers: number;
  activePolicies: number;
  totalClaims: number;
  pendingClaims: number;
  approvedClaims: number;
  rejectedClaims: number;
  pendingDocuments: number;
  totalClaimedAmount: number;
  totalApprovedAmount: number;
  averageProcessingHours: number;
  claimsByStatus: ChartSeriesPoint[];
  claimsByCategory: ChartSeriesPoint[];
  monthlyTrends: MonthlyTrendPoint[];
  topEmployeeWorkloads: EmployeeWorkloadItem[];
}

export interface DashboardQueueItem {
  id: number;
  referenceNumber: string;
  title: string;
  status: string;
  priority: string;
  dateUtc: string;
}

export interface EmployeeActivityItem {
  id: number;
  action: string;
  entityType: string;
  entityId: string;
  occurredAt: string;
}

export interface EmployeeDashboardData {
  assignedClaimsCount: number;
  openCasesCount: number;
  overdueCasesCount: number;
  documentsAwaitingVerificationCount: number;
  openSupportTicketsCount: number;
  assignedClaims: DashboardQueueItem[];
  attentionCases: DashboardQueueItem[];
  pendingDocuments: DashboardQueueItem[];
  recentActivities: EmployeeActivityItem[];
}

export interface ReportCatalogItem {
  key: string;
  title: string;
  description: string;
}

export interface ReportPageData {
  reportKey: string;
  title: string;
  columns: string[];
  rows: string[][];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}
