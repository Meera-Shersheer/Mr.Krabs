import type { SortDirection } from "../../api/pagination";

export type TransactionType = "Income" | "Expense";
export type TransactionSort = "date" | "amount" | "name";

export interface Transaction {
	id: number;
	name: string;
	amount: number;
	date: string;
	type: TransactionType;
	workspaceId: number;
	categoryId: number;
	categoryName: string;
	createdByUserId: string;
	rowVersion: string;
}

export interface CreateTransactionDto {
	name: string;
	categoryName: string;
	amount: number;
	date: string;
	type: TransactionType;
	timeZoneId: string;
}

export interface UpdateTransactionDto extends CreateTransactionDto {
	rowVersion: string;
}

export interface TransactionSearchFilters {
	q: string;
	startDate: string;
	endDate: string;
	categoryId: number | null;
	type: TransactionType | "";
	minAmount: string;
	maxAmount: string;
	sort: TransactionSort;
	direction: SortDirection;
}

export interface TransactionSearchRequest extends TransactionSearchFilters {
	page: number;
	pageSize: number;
}
