import { useState } from "react";
import { validateKeyword } from "../../lib/searchValidation";
import type { CategorySearchFilters } from "./types";

interface Props {
	initialFilters: CategorySearchFilters;
	onApply: (filters: CategorySearchFilters) => void;
	onReset: () => void;
	busy?: boolean;
}

export function CategorySearchForm({
	initialFilters,
	onApply,
	onReset,
	busy = false,
}: Props) {
	const [draft, setDraft] = useState<CategorySearchFilters>(initialFilters);
	const [error, setError] = useState<string | null>(null);

	const update = (patch: Partial<CategorySearchFilters>) => {
		setDraft((current) => ({ ...current, ...patch }));
	};

	const handleSubmit = (event: React.FormEvent) => {
		event.preventDefault();

		const next = { ...draft, q: draft.q.trim() };
		const validationError = validateKeyword(next.q);
		if (validationError) {
			setError(validationError);
			return;
		}

		setError(null);
		setDraft(next);
		onApply(next);
	};

	const handleReset = () => {
		setDraft(initialFilters);
		setError(null);
		onReset();
	};

	return (
		<form onSubmit={handleSubmit}>
			<h3>Search categories</h3>

			<div>
				<label htmlFor="category-search-q">Keyword</label>
				<input
					id="category-search-q"
					value={draft.q}
					maxLength={100}
					placeholder="Category name"
					onChange={(event) => update({ q: event.target.value })}
				/>
			</div>

			<div>
				<label htmlFor="category-search-used">Usage</label>
				<select
					id="category-search-used"
					value={draft.used === null ? "" : String(draft.used)}
					onChange={(event) =>
						update({
							used:
								event.target.value === ""
									? null
									: event.target.value === "true",
						})
					}
				>
					<option value="">Any usage</option>
					<option value="true">Used</option>
					<option value="false">Unused</option>
				</select>
			</div>

			<div>
				<label htmlFor="category-search-sort">Sort by</label>
				<select
					id="category-search-sort"
					value={draft.sort}
					onChange={(event) =>
						update({ sort: event.target.value as CategorySearchFilters["sort"] })
					}
				>
					<option value="name">Name</option>
					<option value="transactionCount">Transaction count</option>
				</select>
			</div>

			<div>
				<label htmlFor="category-search-direction">Direction</label>
				<select
					id="category-search-direction"
					value={draft.direction}
					onChange={(event) =>
						update({
							direction: event.target.value as CategorySearchFilters["direction"],
						})
					}
				>
					<option value="asc">Ascending</option>
					<option value="desc">Descending</option>
				</select>
			</div>

			{error && (
				<p role="alert" style={{ color: "red" }}>
					{error}
				</p>
			)}

			<button type="submit" disabled={busy}>
				Apply filters
			</button>
			<button type="button" onClick={handleReset} disabled={busy}>
				Reset
			</button>
		</form>
	);
}
