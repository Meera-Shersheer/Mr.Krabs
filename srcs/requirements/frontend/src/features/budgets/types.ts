export interface Budget {
	id: number;
	categoryId: number;
	categoryName: string;
	monthlyLimit: number;
	amountSpent: number;
	remainingAmount: number;
}

export interface CreateBudgetDto {
	categoryName: string;
	monthlyLimit: number;
	date: string; // "YYYY-MM-01"
}

export type UpdateBudgetDto = CreateBudgetDto;
