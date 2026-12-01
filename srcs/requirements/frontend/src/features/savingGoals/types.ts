export interface SavingGoal {
	id: number;
	name: string;
	targetAmount: number;
	savedAmount: number;
	createdByUserId: string;
	rowVersion: string;
}

export interface CreateSavingGoalDto {
	name: string;
	targetAmount: number;
}

export interface UpdateSavingGoalDto extends CreateSavingGoalDto {
	rowVersion: string;
}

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
	timeZoneId: string;
}
