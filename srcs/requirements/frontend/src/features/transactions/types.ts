// features/transactions/types.ts

// Backend sends enums as strings (JsonStringEnumConverter).
export type TransactionType = "Income" | "Expense";

// Backend: TransactionDto
export interface Transaction {
	id: number;
	name: string;
	amount: number; // decimal -> number
	date: string; // DateOnly -> "YYYY-MM-DD"
	type: TransactionType;
	workspaceId: number;
	categoryId: number;
	categoryName: string;
	createdByUserId: string;
}

// Backend: CreateTransactionDto
export interface CreateTransactionDto {
	name: string;
	categoryName: string;
	amount: number;
	date: string; // "YYYY-MM-DD"
	type: TransactionType;
}

// Backend: UpdateTransactionDto (same shape as create)
export type UpdateTransactionDto = CreateTransactionDto;
