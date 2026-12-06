import { useCallback, useEffect, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
import { BUDGET_EVENTS } from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { budgetService } from "./budgetService";
import type { Budget, CreateBudgetDto, UpdateBudgetDto } from "./types";

/** Budgets of the active workspace. */
export function useBudgets(workspaceId: number | null) {
	const [budgets, setBudgets] = useState<Budget[]>([]);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const refresh = useCallback(async () => {
		if (workspaceId == null) {
			setBudgets([]);
			setIsLoading(false);
			return;
		}
		setIsLoading(true);
		setError(null);
		try {
			setBudgets(await budgetService.getAll(workspaceId));
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	useRealtimeRefresh(BUDGET_EVENTS, refresh, {
		enabled: workspaceId != null,
	});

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

	return { budgets, isLoading, error, refresh, create, update, remove };
}
