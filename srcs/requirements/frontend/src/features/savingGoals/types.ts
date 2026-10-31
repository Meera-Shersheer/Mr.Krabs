export interface SavingGoal {
	id: number;
	name: string;
	targetAmount: number;
	savedAmount: number;
	isShared: boolean;
	isOwner: boolean;
}

export interface CreateSavingGoalDto {
	name: string;
	targetAmount: number;
	isShared: boolean;
}

export interface UpdateSavingGoalDto {
	name: string;
	targetAmount: number;
}