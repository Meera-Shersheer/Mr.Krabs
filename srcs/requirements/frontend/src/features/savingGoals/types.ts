// features/savingGoals/types.ts

// Backend: SavingGoalDto
export interface SavingGoal {
	id: number;
	name: string;
	targetAmount: number;
	savedAmount: number;
	createdByUserId: string;
}

// Backend: CreateSavingGoalDto
export interface CreateSavingGoalDto {
	name: string;
	targetAmount: number;
}

// Backend: UpdateSavingGoalDto (same shape as create)
export type UpdateSavingGoalDto = CreateSavingGoalDto;

// Backend: SavingGoalContributionDto
export interface SavingGoalContribution {
	id: number;
	savingGoalId: number;
	createdByUserId: string;
	createdByUserName: string;
	amount: number;
	date: string; // DateOnly -> "YYYY-MM-DD"
}

// Backend: ContributeToSavingGoalDto
export interface ContributeToSavingGoalDto {
	amount: number;
	date: string; // "YYYY-MM-DD"
}
