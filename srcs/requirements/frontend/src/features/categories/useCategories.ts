
import { useCallback, useEffect, useRef, useState } from "react";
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

type CategoryLoadState = {
	key: string;
	categories: Category[];
	result: PaginatedResult<Category> | null;
	isLoading: boolean;
	error: string | null;
};

export function useCategories(
	workspaceId: number | null,
	filters?: CategorySearchFilters,
	page = 1,
	pageSize = DEFAULT_PAGE_SIZE
) {
	const [loadState, setLoadState] = useState<CategoryLoadState | null>(null);
	const requestId = useRef(0);

	const isSearch = filters != null;
	const q = filters?.q ?? "";
	const used = filters?.used ?? null;
	const sort = filters?.sort ?? "name";
	const direction = filters?.direction ?? "asc";

	const requestKey = JSON.stringify([
		workspaceId,
		isSearch,
		q,
		used,
		sort,
		direction,
		page,
		pageSize,
	]);

	const fetchCategories = useCallback(async () => {
		if (workspaceId == null) {
			return { categories: [], result: null };
		}

		if (isSearch) {
			const result = await categoryService.search(workspaceId, {
				q,
				used,
				sort,
				direction,
				page,
				pageSize,
			});

			return {
				categories: result.items,
				result,
			};
		}

		return {
			categories: await categoryService.getAll(workspaceId),
			result: null,
		};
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

	const refresh = useCallback(async () => {
		const currentRequestId = ++requestId.current;
		if (workspaceId == null) {
			setLoadState({
				key: requestKey,
				categories: [],
				result: null,
				isLoading: false,
				error: null,
			});
			return;
		}

		setLoadState((previous) => ({
			key: requestKey,
			categories:
				previous?.key === requestKey ? previous.categories : [],
			result: previous?.key === requestKey ? previous.result : null,
			isLoading: true,
			error: null,
		}));

		try {
			const data = await fetchCategories();

			if (requestId.current === currentRequestId) {
				setLoadState({
					key: requestKey,
					...data,
					isLoading: false,
					error: null,
				});
			}
		} catch (e) {
			if (requestId.current === currentRequestId) {
				setLoadState((previous) => ({
					key: requestKey,
					categories:
						previous?.key === requestKey ? previous.categories : [],
					result: previous?.key === requestKey ? previous.result : null,
					isLoading: false,
					error: getFriendlyErrorMessage(e),
				}));
			}
		}
	}, [workspaceId, requestKey, fetchCategories]);

	useEffect(() => {
		if (workspaceId == null) return;

		let cancelled = false;
		const currentRequestId = ++requestId.current;

		fetchCategories()
			.then((data) => {
				if (cancelled || requestId.current !== currentRequestId) return;

				setLoadState({
					key: requestKey,
					...data,
					isLoading: false,
					error: null,
				});
			})
			.catch((e: unknown) => {
				if (cancelled || requestId.current !== currentRequestId) return;

				setLoadState((previous) => ({
					key: requestKey,
					categories:
						previous?.key === requestKey
							? previous.categories
							: [],
					result:
						previous?.key === requestKey ? previous.result : null,
					isLoading: false,
					error: getFriendlyErrorMessage(e),
				}));
			});

		return () => {
			cancelled = true;
		};
	}, [workspaceId, requestKey, fetchCategories]);

	const currentState =
		loadState?.key === requestKey ? loadState : null;

	const categories = currentState?.categories ?? [];
	const result = currentState?.result ?? null;
	const isLoading =
		workspaceId != null && (currentState?.isLoading ?? true);
	const error = currentState?.error ?? null;

	// Search results also depend on transaction and budget references, because
	// they drive the transaction count and the "used" filter.
	const events = isSearch
		? [...CATEGORY_EVENTS, ...TRANSACTION_EVENTS, ...BUDGET_EVENTS]
		: CATEGORY_EVENTS;

	const pauseRealtimeRefresh = useRealtimeRefresh(events, refresh, {
		enabled: workspaceId != null,
	});

	const create = async (dto: CreateCategoryDto) => {
		if (workspaceId == null) return;
		const resumeRealtimeRefresh = pauseRealtimeRefresh();
		try {
			await categoryService.create(workspaceId, dto);
		} catch (e) {
			resumeRealtimeRefresh(false);
			throw e;
		}
		resumeRealtimeRefresh(true);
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

		setLoadState((previous) => ({
			key: requestKey,
			categories:
				previous?.key === requestKey ? previous.categories : [],
			result: previous?.key === requestKey ? previous.result : null,
			isLoading: previous?.key === requestKey
				? previous.isLoading
				: false,
			error: null,
		}));

		try {
			await categoryService.remove(workspaceId, id, rowVersion);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	return { categories, result, isLoading, error, refresh, create, update, remove,};
}
