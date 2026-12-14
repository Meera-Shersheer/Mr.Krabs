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

export interface DashboardSummary {
	totalIncome: number;
	totalExpenses: number;
	totalBalance: number;
	totalSavings: number;
	availableToSpend: number;
}

export interface DashboardCharts {
	incomeVsExpenses: DashboardPeriod[];
	runningBalance: BalancePoint[];
	expensesByCategory: CategoryTotal[];
}

export interface DashboardReport {
	startDate: string;
	endDate: string;
	categoryId: number | null;
	granularity: DashboardGranularity;
	summary: DashboardSummary;
	charts: DashboardCharts;
	activityInsights: DashboardInsights;
	categoryOptions: DashboardCategory[];
	transactionScope: "workspace" | "category";
	savingsScope: "workspace";
}

export interface DashboardFilters {
	startDate: string;
	endDate: string;
	categoryId: number | null;
}
