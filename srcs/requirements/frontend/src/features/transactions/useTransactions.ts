
import { useCallback, useEffect, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
import type { PaginatedResult } from "../../api/pagination";
import { CATEGORY_EVENTS, TRANSACTION_EVENTS } from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { transactionService } from "./transactionService";
import type {
	Transaction,
	CreateTransactionDto,
	UpdateTransactionDto,
	TransactionSearchFilters,
} from "./types";

/**
 * Transactions of the active workspace, filtered and paged by the backend.
 * Create/update throw so the form can display backend validation messages;
 * failed deletes are surfaced by the page.
 */
export function useTransactions(
	workspaceId: number | null,
	filters: TransactionSearchFilters,
	page: number,
	pageSize: number
) {
	const {
		q,
		startDate,
		endDate,
		categoryId,
		type,
		minAmount,
		maxAmount,
		sort,
		direction,
	} = filters;

	const [result, setResult] = useState<PaginatedResult<Transaction> | null>(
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
				await transactionService.search(workspaceId, {
					q,
					startDate,
					endDate,
					categoryId,
					type,
					minAmount,
					maxAmount,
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
		startDate,
		endDate,
		categoryId,
		type,
		minAmount,
		maxAmount,
		sort,
		direction,
		page,
		pageSize,
	]);

useEffect(() => {
    if (workspaceId == null) {
        return;
    }

    let cancelled = false;

    const load = async () => {
        try {
            const data = await transactionService.search(workspaceId, {
                q,
                startDate,
                endDate,
                categoryId,
                type,
                minAmount,
                maxAmount,
                sort,
                direction,
                page,
                pageSize,
            });

            if (!cancelled) {
                setResult(data);
                setError(null);
            }
        } catch (e) {
            if (!cancelled) {
                setError(getFriendlyErrorMessage(e));
            }
        } finally {
            if (!cancelled) {
                setIsLoading(false);
            }
        }
    };

    void load();

    return () => {
        cancelled = true;
    };
}, [
    workspaceId, q, startDate, endDate, categoryId,
    type, minAmount, maxAmount, sort, direction, page, pageSize,
]);

    // try {
    //   const data = await transactionService.getAll();
    //   setTransactions(data);
    // } catch (e) {
    //   setError(e instanceof Error ? e.message : "Something went wrong");
    // } finally {
    //   setIsLoading(false);
    // }


	// Category changes also affect the category name shown on each transaction.
	useRealtimeRefresh([...TRANSACTION_EVENTS, ...CATEGORY_EVENTS], refresh, {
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

	return {
		transactions: result?.items ?? [],
		result,
		isLoading,
		error,
		refresh,
		create,
		update,
		remove,
	};
}
