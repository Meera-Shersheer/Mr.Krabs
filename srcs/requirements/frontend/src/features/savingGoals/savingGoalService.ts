// features/savingGoals/savingGoalService.ts
import { http } from "../../api/http";
import type { PaginatedResult } from "../../api/pagination";
import { toQueryString } from "../../api/query";
import type {
	SavingGoal,
	CreateSavingGoalDto,
	UpdateSavingGoalDto,
	SavingGoalContribution,
	ContributeToSavingGoalDto,
	SavingGoalSearchRequest,
} from "./types";

const base = (workspaceId: number) => `/workspaces/${workspaceId}/saving-goals`;

export const savingGoalService = {
	getAll: (workspaceId: number) => http<SavingGoal[]>(base(workspaceId)),

	search: (workspaceId: number, request: SavingGoalSearchRequest) =>
		http<PaginatedResult<SavingGoal>>(
			`${base(workspaceId)}/search?${toQueryString(request)}`
		),

	getById: (workspaceId: number, id: number) =>
		http<SavingGoal>(`${base(workspaceId)}/${id}`),

	create: (workspaceId: number, dto: CreateSavingGoalDto) =>
		http<SavingGoal>(base(workspaceId), {
			method: "POST",
			body: JSON.stringify(dto),
		}),

	update: (workspaceId: number, id: number, dto: UpdateSavingGoalDto) =>
		http<void>(`${base(workspaceId)}/${id}`, {
			method: "PUT",
			body: JSON.stringify(dto),
		}),

	remove: (workspaceId: number, id: number, rowVersion: string) => {
		const params = new URLSearchParams({ rowVersion });
		return http<void>(`${base(workspaceId)}/${id}?${params.toString()}`, {
			method: "DELETE",
		});
	},

	getContributions: (workspaceId: number, id: number) =>
		http<SavingGoalContribution[]>(`${base(workspaceId)}/${id}/contributions`),

	addContribution: (
		workspaceId: number,
		id: number,
		dto: ContributeToSavingGoalDto
	) =>
		http<SavingGoalContribution>(`${base(workspaceId)}/${id}/contributions`, {
			method: "POST",
			body: JSON.stringify(dto),
		}),

	removeContribution: (workspaceId: number, id: number, contributionId: number) =>
		http<void>(`${base(workspaceId)}/${id}/contributions/${contributionId}`, {
			method: "DELETE",
		}),
};
