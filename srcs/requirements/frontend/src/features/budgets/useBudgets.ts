import { useCallback, useEffect, useState } from "react";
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
			setError(e instanceof Error ? e.message : "Something went wrong");
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	const create = async (dto: CreateBudgetDto) => {
		if (workspaceId == null) return;
		await budgetService.create(workspaceId, dto);
		await refresh();
	};

	const update = async (id: number, dto: UpdateBudgetDto) => {
		if (workspaceId == null) return;
		await budgetService.update(workspaceId, id, dto);
		await refresh();
	};

	const remove = async (id: number, rowVersion: string) => {
		if (workspaceId == null) return;
		setError(null);
		try {
			await budgetService.remove(workspaceId, id, rowVersion);
			await refresh();
		} catch (e) {
			setError(e instanceof Error ? e.message : "Something went wrong");
		}
	};

	return { budgets, isLoading, error, refresh, create, update, remove };
}
