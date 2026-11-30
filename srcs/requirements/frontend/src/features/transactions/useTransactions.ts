import { useCallback, useEffect, useState } from "react";
import { transactionService } from "./transactionService";
import type { Transaction, CreateTransactionDto, UpdateTransactionDto } from "./types";

/**
 * Transactions of the active workspace. Create/update throw so the form can
 * display backend validation messages; delete stores the error in state.
 */
export function useTransactions(workspaceId: number | null) {
	const [transactions, setTransactions] = useState<Transaction[]>([]);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const refresh = useCallback(async () => {
		if (workspaceId == null) {
			setTransactions([]);
			setIsLoading(false);
			return;
		}
		setIsLoading(true);
		setError(null);
		try {
			setTransactions(await transactionService.getAll(workspaceId));
		} catch (e) {
			setError(e instanceof Error ? e.message : "Something went wrong");
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	const create = async (dto: CreateTransactionDto) => {
		if (workspaceId == null) return;
		await transactionService.create(workspaceId, dto);
		await refresh();
	};

	const update = async (id: number, dto: UpdateTransactionDto) => {
		if (workspaceId == null) return;
		await transactionService.update(workspaceId, id, dto);
		await refresh();
	};

	const remove = async (id: number, rowVersion: string) => {
		if (workspaceId == null) return;
		setError(null);
		try {
			await transactionService.remove(workspaceId, id, rowVersion);
			await refresh();
		} catch (e) {
			setError(e instanceof Error ? e.message : "Something went wrong");
		}
	};

	return { transactions, isLoading, error, refresh, create, update, remove };
}
