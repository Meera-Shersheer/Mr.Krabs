
import { useCallback, useEffect, useRef, useState } from "react";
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

	const requestKey = JSON.stringify({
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
	});

	const [loadState, setLoadState] = useState<{
		key: string;
		result: PaginatedResult<SavingGoal> | null;
		error: string | null;
		isLoading: boolean;
	} | null>(null);
	const requestId = useRef(0);

	const fetchGoals = useCallback(() => {
		if (workspaceId == null) {
			return Promise.resolve(null);
		}

		return savingGoalService.search(workspaceId, {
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
		});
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
		if (workspaceId == null) return;

		let cancelled = false;
		const currentRequestId = ++requestId.current;

		fetchGoals()
			.then((data) => {
				if (!cancelled && requestId.current === currentRequestId) {
					setLoadState({
						key: requestKey,
						result: data,
						error: null,
						isLoading: false,
					});
				}
			})
			.catch((e) => {
				if (!cancelled && requestId.current === currentRequestId) {
					setLoadState({
						key: requestKey,
						result: null,
						error: getFriendlyErrorMessage(e),
						isLoading: false,
					});
				}
			});

		return () => {
			cancelled = true;
		};
	}, [fetchGoals, requestKey, workspaceId]);

	const refresh = useCallback(async () => {
		const currentRequestId = ++requestId.current;
		if (workspaceId == null) {
			setLoadState({
				key: requestKey,
				result: null,
				error: null,
				isLoading: false,
			});
			return;
		}

		setLoadState({
			key: requestKey,
			result: null,
			error: null,
			isLoading: true,
		});

		try {
			const data = await fetchGoals();

			if (requestId.current === currentRequestId) {
				setLoadState({
					key: requestKey,
					result: data,
					error: null,
					isLoading: false,
				});
			}
		} catch (e) {
			if (requestId.current === currentRequestId) {
				setLoadState({
					key: requestKey,
					result: null,
					error: getFriendlyErrorMessage(e),
					isLoading: false,
				});
			}
		}
	}, [workspaceId, requestKey, fetchGoals]);

	const currentState =
		loadState?.key === requestKey ? loadState : null;

	const result = workspaceId == null ? null : currentState?.result ?? null;
	const error = currentState?.error ?? null;
	const isLoading =
		workspaceId != null && (!currentState || currentState.isLoading);

	// Contributions change SavedAmount, which drives the calculated filters.
	const pauseRealtimeRefresh = useRealtimeRefresh(
		[...SAVING_GOAL_EVENTS, ...SAVING_GOAL_CONTRIBUTION_EVENTS],
		refresh,
		{ enabled: workspaceId != null }
	);

	const create = async (dto: CreateSavingGoalDto) => {
		if (workspaceId == null) return;
		const resumeRealtimeRefresh = pauseRealtimeRefresh();
		try {
			await savingGoalService.create(workspaceId, dto);
		} catch (e) {
			resumeRealtimeRefresh(false);
			throw e;
		}
		resumeRealtimeRefresh(true);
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
	const requestKey = `${workspaceId}:${goalId}`;

	const [loadState, setLoadState] = useState<{
		key: string;
		contributions: SavingGoalContribution[];
		error: string | null;
		isLoading: boolean;
	} | null>(null);

	const fetchContributions = useCallback(() => {
		if (workspaceId == null || goalId == null) {
			return Promise.resolve([]);
		}

		return savingGoalService.getContributions(workspaceId, goalId);
	}, [workspaceId, goalId]);

	useEffect(() => {
		if (workspaceId == null || goalId == null) return;

		let cancelled = false;

		fetchContributions()
			.then((data) => {
				if (!cancelled) {
					setLoadState({
						key: requestKey,
						contributions: data,
						error: null,
						isLoading: false,
					});
				}
			})
			.catch((e) => {
				if (!cancelled) {
					setLoadState({
						key: requestKey,
						contributions: [],
						error: getFriendlyErrorMessage(e),
						isLoading: false,
					});
				}
			});

		return () => {
			cancelled = true;
		};
	}, [fetchContributions, requestKey, workspaceId, goalId]);

	const refresh = useCallback(async () => {
		if (workspaceId == null || goalId == null) {
			setLoadState({
				key: requestKey,
				contributions: [],
				error: null,
				isLoading: false,
			});
			return;
		}

		setLoadState({
			key: requestKey,
			contributions: [],
			error: null,
			isLoading: true,
		});

		try {
			const data = await fetchContributions();

			setLoadState({
				key: requestKey,
				contributions: data,
				error: null,
				isLoading: false,
			});
		} catch (e) {
			setLoadState({
				key: requestKey,
				contributions: [],
				error: getFriendlyErrorMessage(e),
				isLoading: false,
			});
		}
	}, [workspaceId, goalId, requestKey, fetchContributions]);

	const currentState =
		loadState?.key === requestKey ? loadState : null;

	const contributions = currentState?.contributions ?? [];
	const error = currentState?.error ?? null;
	const isLoading =
		workspaceId != null &&
		goalId != null &&
		(!currentState || currentState.isLoading);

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
