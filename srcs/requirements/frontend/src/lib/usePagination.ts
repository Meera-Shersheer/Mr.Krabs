import { useCallback, useEffect, useState } from "react";
import { DEFAULT_PAGE_SIZE } from "../api/pagination";
import type { PaginatedResult } from "../api/pagination";

/** Page and page-size state shared by the paginated search pages. */
export function usePaginationState() {
	const [page, setPage] = useState(1);
	const [pageSize, setPageSize] = useState<number>(DEFAULT_PAGE_SIZE);

	const resetPage = useCallback(() => setPage(1), []);

	const changePageSize = useCallback((size: number) => {
		setPageSize(size);
		setPage(1);
	}, []);

	return { page, setPage, pageSize, changePageSize, resetPage };
}

/**
 * Keeps the current page in range after a delete or a realtime update shrinks
 * the result set.
 */
export function usePageClamp<T>(
	result: PaginatedResult<T> | null,
	page: number,
	setPage: (page: number) => void
) {
	useEffect(() => {
		if (!result) return;

		const lastPage = Math.max(result.totalPages, 1);
		if (page > lastPage) setPage(lastPage);
	}, [result, page, setPage]);
}
