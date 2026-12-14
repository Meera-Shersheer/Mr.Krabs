export type SortDirection = "asc" | "desc";

export interface PaginatedResult<T> {
	page: number;
	pageSize: number;
	total: number;
	totalPages: number;
	items: T[];
}

export const DEFAULT_PAGE_SIZE = 25;

export const PAGE_SIZE_OPTIONS = [10, 25, 50, 100] as const;
