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

export interface SavingGoalMember {
	userId: string;
	name: string;
	email: string;
	isOwner: boolean;
}

export interface AddSavingGoalMemberDto {
	email: string;
}

export interface SavingGoalContribution {
  id: number;
  userId: string;
  contributorName: string;
  amount: number;
  date: string;
}

export interface ContributeToSavingGoalDto {
  amount: number;
}