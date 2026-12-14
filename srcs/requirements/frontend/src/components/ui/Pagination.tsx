import { PAGE_SIZE_OPTIONS } from "../../api/pagination";
import { Button } from "./Primitives";

interface PaginationProps {
	page: number;
	pageSize: number;
	total: number;
	totalPages: number;
	onPageChange: (page: number) => void;
	onPageSizeChange: (pageSize: number) => void;
	disabled?: boolean;
}

export function Pagination({
	page,
	pageSize,
	total,
	totalPages,
	onPageChange,
	onPageSizeChange,
	disabled = false,
}: PaginationProps) {
	const hasResults = total > 0;
	const lastPage = Math.max(totalPages, 1);
	const currentPage = Math.min(page, lastPage);
	const start = hasResults ? (currentPage - 1) * pageSize + 1 : 0;
	const end = hasResults ? Math.min(currentPage * pageSize, total) : 0;
	const canGoPrevious = !disabled && currentPage > 1;
	const canGoNext = !disabled && totalPages > 0 && currentPage < totalPages;

	return (
		<nav
			aria-label="Pagination"
			className="mt-6 flex flex-col gap-3 rounded-card border border-ink-100 bg-white p-4 shadow-card sm:flex-row sm:items-center sm:justify-between"
		>
			<p className="text-sm text-ink-500">
				{hasResults ? `Showing ${start}–${end} of ${total}` : "No results"}
			</p>

			<div className="flex flex-wrap items-center gap-2">
				<label
					htmlFor="pagination-page-size"
					className="text-xs font-semibold text-ink-500"
				>
					Per page
				</label>
				<select
					id="pagination-page-size"
					value={pageSize}
					disabled={disabled}
					onChange={(event) => onPageSizeChange(Number(event.target.value))}
					className="w-auto py-1.5 text-xs"
				>
					{PAGE_SIZE_OPTIONS.map((size) => (
						<option key={size} value={size}>
							{size}
						</option>
					))}
				</select>

				<Button
					variant="secondary"
					size="sm"
					onClick={() => onPageChange(1)}
					disabled={!canGoPrevious}
				>
					First
				</Button>
				<Button
					variant="secondary"
					size="sm"
					onClick={() => onPageChange(currentPage - 1)}
					disabled={!canGoPrevious}
				>
					Previous
				</Button>

				<span className="px-1 text-xs font-semibold text-ink-600">
					Page {currentPage} of {lastPage}
				</span>

				<Button
					variant="secondary"
					size="sm"
					onClick={() => onPageChange(currentPage + 1)}
					disabled={!canGoNext}
				>
					Next
				</Button>
				<Button
					variant="secondary"
					size="sm"
					onClick={() => onPageChange(lastPage)}
					disabled={!canGoNext}
				>
					Last
				</Button>
			</div>
		</nav>
	);
}
