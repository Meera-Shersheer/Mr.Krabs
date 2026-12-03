export interface Budget {
	id: number;
	categoryId: number;
	categoryName: string;
	date: string;
	monthlyLimit: number;
	amountSpent: number;
	remainingAmount: number;
	rowVersion: string;
}

export interface CreateBudgetDto {
	categoryName: string;
	monthlyLimit: number;
	date: string; // "YYYY-MM-01"
}

export interface UpdateBudgetDto extends CreateBudgetDto {
	rowVersion: string;
}
