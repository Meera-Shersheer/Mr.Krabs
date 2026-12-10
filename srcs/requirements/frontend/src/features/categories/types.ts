import type { SortDirection } from "../../api/pagination";

export type CategorySort = "name" | "transactionCount";

export interface Category {
	id: number;
	workspaceId: number;
	createdByUserId: string;
	name: string;
	rowVersion: string;
	/** Only present in category search results. */
	transactionCount?: number;
}

export interface CreateCategoryDto {
	name: string;
}

export interface UpdateCategoryDto extends CreateCategoryDto {
	rowVersion: string;
}

export interface CategorySearchFilters {
	q: string;
	used: boolean | null;
	sort: CategorySort;
	direction: SortDirection;
}

export interface CategorySearchRequest extends CategorySearchFilters {
	page: number;
	pageSize: number;
}
