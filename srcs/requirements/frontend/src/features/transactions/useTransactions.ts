import { useCallback, useEffect, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
import { TRANSACTION_EVENTS } from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { transactionService } from "./transactionService";
import type { Transaction, CreateTransactionDto, UpdateTransactionDto } from "./types";

/**
 * Transactions of the active workspace. Create/update throw so the form can
 * display backend validation messages; failed deletes are surfaced by the page.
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
			setError(getFriendlyErrorMessage(e));
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	// Other users' changes arrive as payload-less signals; refetch to stay in
	// sync (and to pick up the fresh RowVersions).
	useRealtimeRefresh(TRANSACTION_EVENTS, refresh, {
		enabled: workspaceId != null,
	});

	const create = async (dto: CreateTransactionDto) => {
		if (workspaceId == null) return;
		try {
			await transactionService.create(workspaceId, dto);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	const update = async (id: number, dto: UpdateTransactionDto) => {
		if (workspaceId == null) return;
		try {
			await transactionService.update(workspaceId, id, dto);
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
			await transactionService.remove(workspaceId, id, rowVersion);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	return { transactions, isLoading, error, refresh, create, update, remove };
}
