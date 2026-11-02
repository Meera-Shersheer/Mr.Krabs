import { http } from "../../api/http";
import type {
	SavingGoal,
	CreateSavingGoalDto,
	UpdateSavingGoalDto,
	SavingGoalMember,
	AddSavingGoalMemberDto,
	SavingGoalContribution,
	ContributeToSavingGoalDto,
} from "./types";

const BASE = "/savinggoals";

export const savingGoalService = {
	getAll: () => http<SavingGoal[]>(BASE),

	getById: (id: number) => http<SavingGoal>(`${BASE}/${id}`),

	create: (dto: CreateSavingGoalDto) =>
		http<SavingGoal>(BASE, {
			method: "POST",
			body: JSON.stringify(dto),
		}),

	update: (id: number, dto: UpdateSavingGoalDto) =>
		http<void>(`${BASE}/${id}`, {
			method: "PUT",
			body: JSON.stringify(dto),
		}),

	remove: (id: number) =>
		http<void>(`${BASE}/${id}`, {
			method: "DELETE",
		}),

	getMembers: (goalId: number) =>
		http<SavingGoalMember[]>(`${BASE}/${goalId}/members`),

	addMember: (goalId: number, dto: AddSavingGoalMemberDto) =>
		http<SavingGoalMember>(`${BASE}/${goalId}/members`, {
			method: "POST",
			body: JSON.stringify(dto),
		}),

	removeMember: (goalId: number, userId: string) =>
		http<void>(`${BASE}/${goalId}/members/${encodeURIComponent(userId)}`, {
			method: "DELETE",
		}),

	getContributions: (goalId: number) =>
		http<SavingGoalContribution[]>(`${BASE}/${goalId}/contributions`),

	addContribution: (goalId: number, dto: ContributeToSavingGoalDto) =>
		http<SavingGoalContribution>(`${BASE}/${goalId}/contributions`, {
			method: "POST",
			body: JSON.stringify(dto),
		}),

	removeContribution: (goalId: number, contributionId: number) =>
		http<void>(`${BASE}/${goalId}/contributions/${contributionId}`, {
			method: "DELETE",
		}),
};