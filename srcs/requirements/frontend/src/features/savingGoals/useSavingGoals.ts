import { useCallback, useEffect, useState } from "react";
import { savingGoalService } from "./savingGoalService";
import type { SavingGoal, CreateSavingGoalDto, UpdateSavingGoalDto } from "./types";

export function useSavingGoals() {
	const [goals, setGoals] = useState<SavingGoal[]>([]);
	const [isLoading, setIsLoading] = useState(true);
	const [error, setError] = useState<string | null>(null);

	const refresh = useCallback(async () => {
		setIsLoading(true);
		setError(null);
		try {
			const data = await savingGoalService.getAll();
			setGoals(data);
		} catch (e) {
			setError(e instanceof Error ? e.message : "Something went wrong");
		} finally {
			setIsLoading(false);
		}
	}, []);

	useEffect(() => {
		refresh();
	}, [refresh]);

	const create = async (dto: CreateSavingGoalDto) => {
		await savingGoalService.create(dto);
		await refresh();
	};

	const update = async (id: number, dto: UpdateSavingGoalDto) => {
		await savingGoalService.update(id, dto);
		await refresh();
	};

	const remove = async (id: number) => {
		await savingGoalService.remove(id);
		await refresh();
	};

	return { goals, isLoading, error, create, update, remove, refresh };
}