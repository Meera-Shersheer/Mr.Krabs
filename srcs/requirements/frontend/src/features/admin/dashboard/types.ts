
export interface AdminDashboardSummary {
  totalUsers: number;
  activeAccounts: number;
  suspendedAccounts: number;
  bannedAccounts: number;
  totalWorkspaces: number;
  averageMembersPerWorkspace: number;
  activeSharedGoals: number;
  goalCompletionRatePercent: number;
}

export interface AdminSpendingCategory {
  name: string;
  amount: number;
  percentage: number;
}

export interface AdminSpendingOthers {
  amount: number;
  percentage: number;
  breakdown: AdminSpendingCategory[];
}

export interface AdminDashboardSpending {
  totalExpenses: number;
  othersThresholdPercent: number;
  categories: AdminSpendingCategory[];
  others: AdminSpendingOthers | null;
}
