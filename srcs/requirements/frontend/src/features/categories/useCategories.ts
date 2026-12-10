import { useCallback, useEffect, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
import { DEFAULT_PAGE_SIZE } from "../../api/pagination";
import type { PaginatedResult } from "../../api/pagination";
import {
	BUDGET_EVENTS,
	CATEGORY_EVENTS,
	TRANSACTION_EVENTS,
} from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { categoryService } from "./categoryService";
import type {
	Category,
	CreateCategoryDto,
	UpdateCategoryDto,
	CategorySearchFilters,
} from "./types";

/**
 * Categories of the active workspace.
 *
 * Without filters this returns the full list, which forms use for their
 * dropdowns. With filters it returns the backend's paginated search result.
 * Mutations throw so the form can show the backend message (for example
 * "Category already exists.").
 */
export function useCategories(
	workspaceId: number | null,
	filters?: CategorySearchFilters,
	page = 1,
	pageSize = DEFAULT_PAGE_SIZE
) {
	const [categories, setCategories] = useState<Category[]>([]);
	const [result, setResult] = useState<PaginatedResult<Category> | null>(null);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const isSearch = filters != null;
	const q = filters?.q ?? "";
	const used = filters?.used ?? null;
	const sort = filters?.sort ?? "name";
	const direction = filters?.direction ?? "asc";

	const refresh = useCallback(async () => {
		if (workspaceId == null) {
			setCategories([]);
			setResult(null);
			setIsLoading(false);
			setError(null);
			return;
		}
		setIsLoading(true);
		setError(null);
		try {
			if (isSearch) {
				const pageResult = await categoryService.search(workspaceId, {
					q,
					used,
					sort,
					direction,
					page,
					pageSize,
				});
				setResult(pageResult);
				setCategories(pageResult.items);
			} else {
				setResult(null);
				setCategories(await categoryService.getAll(workspaceId));
			}
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		} finally {
			setIsLoading(false);
		}
	}, [
		workspaceId,
		isSearch,
		q,
		used,
		sort,
		direction,
		page,
		pageSize,
	]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	// Search results also depend on transaction and budget references, because
	// they drive the transaction count and the "used" filter.
	const events = isSearch
		? [...CATEGORY_EVENTS, ...TRANSACTION_EVENTS, ...BUDGET_EVENTS]
		: CATEGORY_EVENTS;

	useRealtimeRefresh(events, refresh, {
		enabled: workspaceId != null,
	});

	const create = async (dto: CreateCategoryDto) => {
		if (workspaceId == null) return;
		try {
			await categoryService.create(workspaceId, dto);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	const update = async (id: number, dto: UpdateCategoryDto) => {
		if (workspaceId == null) return;
		try {
			await categoryService.update(workspaceId, id, dto);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	const remove = async (id: number, rowVersion: string) => {
		if (workspaceId == null) return;
		setError(null);
		try {
			await categoryService.remove(workspaceId, id, rowVersion);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	return { categories, result, isLoading, error, refresh, create, update, remove };
}
