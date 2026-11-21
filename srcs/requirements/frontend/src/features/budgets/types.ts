// features/budgets/types.ts

// Backend: BudgetDto. Note: it does not include the budget month.
export interface Budget {
	id: number;
	categoryId: number;
	categoryName: string;
	monthlyLimit: number;
	amountSpent: number;
	remainingAmount: number;
}

// Backend: CreateBudgetDto (date must be the first day of a month)
export interface CreateBudgetDto {
	categoryName: string;
	monthlyLimit: number;
	date: string; // "YYYY-MM-01"
}

// Backend: UpdateBudgetDto (same shape as create)
export type UpdateBudgetDto = CreateBudgetDto;
