import { PAGE_SIZE_OPTIONS } from "../../api/pagination";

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
		<div
			style={{
				display: "flex",
				flexWrap: "wrap",
				alignItems: "center",
				gap: "0.75rem",
				marginTop: "1rem",
			}}
		>
			<span>
				{hasResults ? `Showing ${start}–${end} of ${total}` : "No results"}
			</span>

			<label htmlFor="pagination-page-size">Per page</label>
			<select
				id="pagination-page-size"
				value={pageSize}
				disabled={disabled}
				onChange={(event) => onPageSizeChange(Number(event.target.value))}
			>
				{PAGE_SIZE_OPTIONS.map((size) => (
					<option key={size} value={size}>
						{size}
					</option>
				))}
			</select>

			<button
				type="button"
				onClick={() => onPageChange(1)}
				disabled={!canGoPrevious}
			>
				First
			</button>
			<button
				type="button"
				onClick={() => onPageChange(currentPage - 1)}
				disabled={!canGoPrevious}
			>
				Previous
			</button>
			<span>
				Page {currentPage} of {lastPage}
			</span>
			<button
				type="button"
				onClick={() => onPageChange(currentPage + 1)}
				disabled={!canGoNext}
			>
				Next
			</button>
			<button
				type="button"
				onClick={() => onPageChange(lastPage)}
				disabled={!canGoNext}
			>
				Last
			</button>
		</div>
	);
}
