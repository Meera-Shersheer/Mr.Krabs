export type TransactionType = "Income" | "Expense";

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
