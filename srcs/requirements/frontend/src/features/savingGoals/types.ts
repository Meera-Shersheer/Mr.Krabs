export interface SavingGoal {
	id: number;
	name: string;
	targetAmount: number;
	savedAmount: number;
	createdByUserId: string;
}

export interface CreateSavingGoalDto {
	name: string;
	targetAmount: number;
}

export type UpdateSavingGoalDto = CreateSavingGoalDto;

export interface SavingGoalContribution {
	id: number;
	savingGoalId: number;
	createdByUserId: string;
	createdByUserName: string;
	amount: number;
	date: string;
}

export interface ContributeToSavingGoalDto {
	amount: number;
	date: string;
}
