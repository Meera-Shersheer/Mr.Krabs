import type { SortDirection } from "../../api/pagination";

export type BudgetStatus = "onTrack" | "overspent";
export type BudgetSort =
	| "categoryName"
	| "month"
	| "limit"
	| "spent"
	| "remainingAmount"
	| "usagePercentage";

export interface Budget {
	id: number;
	categoryId: number;
	categoryName: string;
	date: string;
	monthlyLimit: number;
	amountSpent: number;
	remainingAmount: number;
	rowVersion: string;
	/** Only present in budget search results. */
	usagePercentage?: number;
	status?: BudgetStatus;
}

export interface CreateBudgetDto {
	categoryName: string;
	monthlyLimit: number;
	date: string; // "YYYY-MM-01"
}

export interface UpdateBudgetDto extends CreateBudgetDto {
	rowVersion: string;
}

export interface BudgetSearchFilters {
	q: string;
	categoryId: number | null;
	month: string;
	startMonth: string;
	endMonth: string;
	minLimit: string;
	maxLimit: string;
	minSpent: string;
	maxSpent: string;
	minRemainingAmount: string;
	maxRemainingAmount: string;
	status: "" | BudgetStatus;
	sort: BudgetSort;
	direction: SortDirection;
}

export interface BudgetSearchRequest extends BudgetSearchFilters {
	page: number;
	pageSize: number;
}
