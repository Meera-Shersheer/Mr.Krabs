import type { SortDirection } from "../../api/pagination";

export type SavingGoalStatus = "active" | "completed";
export type SavingGoalSort =
	| "name"
	| "targetAmount"
	| "savedAmount"
	| "remainingAmount"
	| "completionPercentage";

export interface SavingGoal {
	id: number;
	name: string;
	targetAmount: number;
	savedAmount: number;
	createdByUserId: string;
	rowVersion: string;
	/** Only present in saving-goal search results. */
	remainingAmount?: number;
	completionPercentage?: number;
	status?: SavingGoalStatus;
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

export interface SavingGoalSearchFilters {
	q: string;
	status: "" | SavingGoalStatus;
	minTargetAmount: string;
	maxTargetAmount: string;
	minSavedAmount: string;
	maxSavedAmount: string;
	minRemainingAmount: string;
	maxRemainingAmount: string;
	minCompletionPercentage: string;
	maxCompletionPercentage: string;
	sort: SavingGoalSort;
	direction: SortDirection;
}

export interface SavingGoalSearchRequest extends SavingGoalSearchFilters {
	page: number;
	pageSize: number;
}
