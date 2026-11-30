import { useCallback, useEffect, useState } from "react";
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
			setError(e instanceof Error ? e.message : "Something went wrong");
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	const create = async (dto: CreateSavingGoalDto) => {
		if (workspaceId == null) return;
		await savingGoalService.create(workspaceId, dto);
		await refresh();
	};

	const update = async (id: number, dto: UpdateSavingGoalDto) => {
		if (workspaceId == null) return;
		await savingGoalService.update(workspaceId, id, dto);
		await refresh();
	};

	const remove = async (id: number, rowVersion: string) => {
		if (workspaceId == null) return;
		setError(null);
		try {
			await savingGoalService.remove(workspaceId, id, rowVersion);
			await refresh();
		} catch (e) {
			setError(e instanceof Error ? e.message : "Something went wrong");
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
			setError(e instanceof Error ? e.message : "Something went wrong");
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId, goalId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	const add = async (dto: ContributeToSavingGoalDto) => {
		if (workspaceId == null || goalId == null) return;
		await savingGoalService.addContribution(workspaceId, goalId, dto);
		await refresh();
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
			setError(e instanceof Error ? e.message : "Something went wrong");
		}
	};

	return { contributions, isLoading, error, refresh, add, remove };
}
