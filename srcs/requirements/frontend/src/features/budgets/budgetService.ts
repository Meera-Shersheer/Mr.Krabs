// features/budgets/budgetService.ts
import { http } from "../../api/http";
import type { PaginatedResult } from "../../api/pagination";
import { toQueryString } from "../../api/query";
import type {
	Budget,
	CreateBudgetDto,
	UpdateBudgetDto,
	BudgetSearchRequest,
} from "./types";

const base = (workspaceId: number) => `/workspaces/${workspaceId}/budgets`;

export const budgetService = {
	getAll: (workspaceId: number) => http<Budget[]>(base(workspaceId)),

	search: (workspaceId: number, request: BudgetSearchRequest) =>
		http<PaginatedResult<Budget>>(
			`${base(workspaceId)}/search?${toQueryString(request)}`
		),

	getById: (workspaceId: number, id: number) =>
		http<Budget>(`${base(workspaceId)}/${id}`),

	create: (workspaceId: number, dto: CreateBudgetDto) =>
		http<Budget>(base(workspaceId), {
			method: "POST",
			body: JSON.stringify(dto),
		}),

	update: (workspaceId: number, id: number, dto: UpdateBudgetDto) =>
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
};
