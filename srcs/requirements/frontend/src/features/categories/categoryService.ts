// features/categories/categoryService.ts
import { http } from "../../api/http";
import type { PaginatedResult } from "../../api/pagination";
import { toQueryString } from "../../api/query";
import type {
	Category,
	CreateCategoryDto,
	UpdateCategoryDto,
	CategorySearchRequest,
} from "./types";

// Every category endpoint is nested inside a workspace.
const base = (workspaceId: number) => `/workspaces/${workspaceId}/categories`;

export const categoryService = {
	getAll: (workspaceId: number) => http<Category[]>(base(workspaceId)),

	search: (workspaceId: number, request: CategorySearchRequest) =>
		http<PaginatedResult<Category>>(
			`${base(workspaceId)}/search?${toQueryString(request)}`
		),

	getById: (workspaceId: number, id: number) =>
		http<Category>(`${base(workspaceId)}/${id}`),

	create: (workspaceId: number, dto: CreateCategoryDto) =>
		http<Category>(base(workspaceId), {
			method: "POST",
			body: JSON.stringify(dto),
		}),

	update: (workspaceId: number, id: number, dto: UpdateCategoryDto) =>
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
