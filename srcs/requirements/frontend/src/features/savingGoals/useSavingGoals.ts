import { useCallback, useEffect, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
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
} from "./types";

/** Saving goals of the active workspace. */
export function useSavingGoals(workspaceId: number | null) {
	const [goals, setGoals] = useState<SavingGoal[]>([]);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const refresh = useCallback(async () => {
		if (workspaceId == null) {
			setGoals([]);
			setIsLoading(false);
			return;
		}
		setIsLoading(true);
		setError(null);
		try {
			setGoals(await savingGoalService.getAll(workspaceId));
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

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

	return { goals, isLoading, error, refresh, create, update, remove };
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
