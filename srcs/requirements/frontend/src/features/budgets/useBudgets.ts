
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
import { budgetService } from "./budgetService";
import type {
	Budget,
	CreateBudgetDto,
	UpdateBudgetDto,
	BudgetSearchFilters,
} from "./types";

type BudgetLoadState = {
	key: string;
	result: PaginatedResult<Budget> | null;
	isLoading: boolean;
	error: string | null;
};

/** Budgets of the active workspace, filtered and paged by the backend. */
export function useBudgets(
	workspaceId: number | null,
	filters: BudgetSearchFilters,
	page = 1,
	pageSize = DEFAULT_PAGE_SIZE
) {
	const {
		q,
		categoryId,
		month,
		startMonth,
		endMonth,
		minLimit,
		maxLimit,
		minSpent,
		maxSpent,
		minRemainingAmount,
		maxRemainingAmount,
		status,
		sort,
		direction,
	} = filters;

	const [loadState, setLoadState] = useState<BudgetLoadState | null>(null);
	const requestId = useRef(0);

	const requestKey = JSON.stringify([
		workspaceId,
		q,
		categoryId,
		month,
		startMonth,
		endMonth,
		minLimit,
		maxLimit,
		minSpent,
		maxSpent,
		minRemainingAmount,
		maxRemainingAmount,
		status,
		sort,
		direction,
		page,
		pageSize,
	]);

	const fetchBudgets = useCallback(async () => {
		if (workspaceId == null) return null;

		return budgetService.search(workspaceId, {
			q,
			categoryId,
			month,
			startMonth,
			endMonth,
			minLimit,
			maxLimit,
			minSpent,
			maxSpent,
			minRemainingAmount,
			maxRemainingAmount,
			status,
			sort,
			direction,
			page,
			pageSize,
		});
	}, [
		workspaceId,
		q,
		categoryId,
		month,
		startMonth,
		endMonth,
		minLimit,
		maxLimit,
		minSpent,
		maxSpent,
		minRemainingAmount,
		maxRemainingAmount,
		status,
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
				result: null,
				isLoading: false,
				error: null,
			});
			return;
		}

		setLoadState((previous) => ({
			key: requestKey,
			result: previous?.key === requestKey ? previous.result : null,
			isLoading: true,
			error: null,
		}));

		try {
			const result = await fetchBudgets();

			if (requestId.current === currentRequestId) {
				setLoadState({
					key: requestKey,
					result,
					isLoading: false,
					error: null,
				});
			}
		} catch (e) {
			if (requestId.current === currentRequestId) {
				setLoadState((previous) => ({
					key: requestKey,
					result: previous?.key === requestKey ? previous.result : null,
					isLoading: false,
					error: getFriendlyErrorMessage(e),
				}));
			}
		}
	}, [workspaceId, requestKey, fetchBudgets]);

	useEffect(() => {
		if (workspaceId == null) return;

		let cancelled = false;
		const currentRequestId = ++requestId.current;

		fetchBudgets()
			.then((result) => {
				if (cancelled || requestId.current !== currentRequestId) return;

				setLoadState({
					key: requestKey,
					result,
					isLoading: false,
					error: null,
				});
			})
			.catch((e: unknown) => {
				if (cancelled || requestId.current !== currentRequestId) return;

				setLoadState((previous) => ({
					key: requestKey,
					result:
						previous?.key === requestKey ? previous.result : null,
					isLoading: false,
					error: getFriendlyErrorMessage(e),
				}));
			});

		return () => {
			cancelled = true;
		};
	}, [workspaceId, requestKey, fetchBudgets]);

	const currentState =
		loadState?.key === requestKey ? loadState : null;

	const result = currentState?.result ?? null;
	const isLoading =
		workspaceId != null && (currentState?.isLoading ?? true);
	const error = currentState?.error ?? null;

	// Spending comes from transactions, and category names come from categories.
	const pauseRealtimeRefresh = useRealtimeRefresh(
		[...BUDGET_EVENTS, ...TRANSACTION_EVENTS, ...CATEGORY_EVENTS],
		refresh,
		{ enabled: workspaceId != null }
	);

	const create = async (dto: CreateBudgetDto) => {
		if (workspaceId == null) return;
		const resumeRealtimeRefresh = pauseRealtimeRefresh();
		try {
			await budgetService.create(workspaceId, dto);
		} catch (e) {
			resumeRealtimeRefresh(false);
			throw e;
		}
		resumeRealtimeRefresh(true);
	};

	const update = async (id: number, dto: UpdateBudgetDto) => {
		if (workspaceId == null) return;

		try {
			await budgetService.update(workspaceId, id, dto);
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
			result: previous?.key === requestKey ? previous.result : null,
			isLoading:
				previous?.key === requestKey ? previous.isLoading : false,
			error: null,
		}));

		try {
			await budgetService.remove(workspaceId, id, rowVersion);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	return {
		budgets: result?.items ?? [],
		result,
		isLoading,
		error,
		refresh,
		create,
		update,
		remove,
	};
}
