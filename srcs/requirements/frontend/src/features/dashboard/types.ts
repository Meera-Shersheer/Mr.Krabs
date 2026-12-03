export type DashboardGranularity = "day" | "week" | "month";
export type DashboardReportFormat = "csv" | "pdf";

export interface DashboardPeriod {
	startDate: string;
	endDate: string;
	income: number;
	expense: number;
}

export interface BalancePoint {
	date: string;
	balance: number;
}

export interface CategoryTotal {
	categoryId: number;
	name: string;
	expense: number;
	percentage: number;
}

export interface DashboardCategory {
	categoryId: number;
	name: string;
}

export interface DashboardInsights {
	topSpendingCategory: CategoryTotal | null;
	completedSavingGoals: number;
	activeSavingGoals: number;
	budgetsOnTrack: number;
	transactionCount: number;
	categoryCount: number;
}

export interface DashboardReport {
	startDate: string;
	endDate: string;
	categoryId: number | null;
	granularity: DashboardGranularity;
	income: number;
	expense: number;
	openingBalance: number;
	workspaceBalance: number;
	allocatedToSavingGoals: number;
	incomeVsExpenses: DashboardPeriod[];
	runningBalance: BalancePoint[];
	expensesByCategory: CategoryTotal[];
	activityInsights: DashboardInsights;
	categoryOptions: DashboardCategory[];
	transactionScope: "workspace" | "category";
	savingsScope: "workspace";
	netChange: number;
	balance: number;
	availableToSpend: number;
}

export interface DashboardFilters {
	startDate: string;
	endDate: string;
	categoryId: number | null;
}
