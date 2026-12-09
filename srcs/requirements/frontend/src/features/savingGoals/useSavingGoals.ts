import { useCallback, useEffect, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
import { DEFAULT_PAGE_SIZE } from "../../api/pagination";
import type { PaginatedResult } from "../../api/pagination";
import {
	SAVING_GOAL_CONTRIBUTION_EVENTS,
	SAVING_GOAL_EVENTS,
} from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { savingGoalService } from "./savingGoalService";
import type {
	SavingGoal,
	CreateSavingGoalDto,
	UpdateSavingGoalDto,
	SavingGoalContribution,
	ContributeToSavingGoalDto,
	SavingGoalSearchFilters,
} from "./types";

/** Saving goals of the active workspace, filtered and paged by the backend. */
export function useSavingGoals(
	workspaceId: number | null,
	filters: SavingGoalSearchFilters,
	page = 1,
	pageSize = DEFAULT_PAGE_SIZE
) {
	const {
		q,
		status,
		minTargetAmount,
		maxTargetAmount,
		minSavedAmount,
		maxSavedAmount,
		minRemainingAmount,
		maxRemainingAmount,
		minCompletionPercentage,
		maxCompletionPercentage,
		sort,
		direction,
	} = filters;

	const [result, setResult] = useState<PaginatedResult<SavingGoal> | null>(
		null
	);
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
				await savingGoalService.search(workspaceId, {
					q,
					status,
					minTargetAmount,
					maxTargetAmount,
					minSavedAmount,
					maxSavedAmount,
					minRemainingAmount,
					maxRemainingAmount,
					minCompletionPercentage,
					maxCompletionPercentage,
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
		status,
		minTargetAmount,
		maxTargetAmount,
		minSavedAmount,
		maxSavedAmount,
		minRemainingAmount,
		maxRemainingAmount,
		minCompletionPercentage,
		maxCompletionPercentage,
		sort,
		direction,
		page,
		pageSize,
	]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	// Contributions change SavedAmount, which drives the calculated filters.
	useRealtimeRefresh(
		[...SAVING_GOAL_EVENTS, ...SAVING_GOAL_CONTRIBUTION_EVENTS],
		refresh,
		{ enabled: workspaceId != null }
	);

	const create = async (dto: CreateSavingGoalDto) => {
		if (workspaceId == null) return;
		try {
			await savingGoalService.create(workspaceId, dto);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	const update = async (id: number, dto: UpdateSavingGoalDto) => {
		if (workspaceId == null) return;
		try {
			await savingGoalService.update(workspaceId, id, dto);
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
			await savingGoalService.remove(workspaceId, id, rowVersion);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	return {
		goals: result?.items ?? [],
		result,
		isLoading,
		error,
		refresh,
		create,
		update,
		remove,
	};
}

/** Contributions of one saving goal (loaded when the goal is expanded). */
export function useSavingGoalContributions(
	workspaceId: number | null,
	goalId: number | null
) {
	const [contributions, setContributions] = useState<SavingGoalContribution[]>([]);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const refresh = useCallback(async () => {
		if (workspaceId == null || goalId == null) {
			setContributions([]);
			setIsLoading(false);
			return;
		}
		setIsLoading(true);
		setError(null);
		try {
			setContributions(
				await savingGoalService.getContributions(workspaceId, goalId)
			);
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId, goalId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	useRealtimeRefresh(SAVING_GOAL_CONTRIBUTION_EVENTS, refresh, {
		enabled: workspaceId != null && goalId != null,
	});

	const add = async (dto: ContributeToSavingGoalDto) => {
		if (workspaceId == null || goalId == null) return;
		try {
			await savingGoalService.addContribution(workspaceId, goalId, dto);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	const remove = async (contributionId: number) => {
		if (workspaceId == null || goalId == null) return;
		setError(null);
		try {
			await savingGoalService.removeContribution(
				workspaceId,
				goalId,
				contributionId
			);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	return { contributions, isLoading, error, refresh, add, remove };
}
