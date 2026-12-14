import { useState } from "react";
import { validateKeyword } from "../../lib/searchValidation";
import { Alert, Button, Field, Input, Select } from "../../components/ui/Primitives";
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
		<form onSubmit={handleSubmit} className="space-y-4">
			<div>
				<h2 className="text-lg">Search & filter</h2>
				<p className="mt-1 text-sm text-ink-500">
					Find categories by name or usage.
				</p>
			</div>

			<div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
				<Field label="Keyword" htmlFor="category-search-q">
					<Input
						id="category-search-q"
						value={draft.q}
						maxLength={100}
						placeholder="Category name"
						onChange={(event) => update({ q: event.target.value })}
					/>
				</Field>

				<Field label="Usage" htmlFor="category-search-used">
					<Select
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
					</Select>
				</Field>

				<Field label="Sort by" htmlFor="category-search-sort">
					<Select
						id="category-search-sort"
						value={draft.sort}
						onChange={(event) =>
							update({
								sort: event.target.value as CategorySearchFilters["sort"],
							})
						}
					>
						<option value="name">Name</option>
						<option value="transactionCount">Transaction count</option>
					</Select>
				</Field>

				<Field label="Direction" htmlFor="category-search-direction">
					<Select
						id="category-search-direction"
						value={draft.direction}
						onChange={(event) =>
							update({
								direction: event.target
									.value as CategorySearchFilters["direction"],
							})
						}
					>
						<option value="asc">Ascending</option>
						<option value="desc">Descending</option>
					</Select>
				</Field>
			</div>

			{error && <Alert tone="error">{error}</Alert>}

			<div className="flex flex-wrap gap-2">
				<Button type="submit" isLoading={busy}>
					Apply filters
				</Button>
				<Button type="button" variant="secondary" onClick={handleReset} disabled={busy}>
					Reset
				</Button>
			</div>
		</form>
	);
}
