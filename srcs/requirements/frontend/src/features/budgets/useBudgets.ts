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
import { budgetService } from "./budgetService";
import type {
	Budget,
	CreateBudgetDto,
	UpdateBudgetDto,
	BudgetSearchFilters,
} from "./types";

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

	const [result, setResult] = useState<PaginatedResult<Budget> | null>(null);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const refresh = useCallback(async () => {
		if (workspaceId == null) {
			setResult(null);
			setIsLoading(false);
			setError(null);
			return;
		}
		setIsLoading(true);
		setError(null);
		try {
			setResult(
				await budgetService.search(workspaceId, {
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
				})
			);
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		} finally {
			setIsLoading(false);
		}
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

	useEffect(() => {
		refresh();
	}, [refresh]);

	// Spending comes from transactions, and category names come from categories.
	useRealtimeRefresh(
		[...BUDGET_EVENTS, ...TRANSACTION_EVENTS, ...CATEGORY_EVENTS],
		refresh,
		{ enabled: workspaceId != null }
	);

	const create = async (dto: CreateBudgetDto) => {
		if (workspaceId == null) return;
		try {
			await budgetService.create(workspaceId, dto);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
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
		setError(null);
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
