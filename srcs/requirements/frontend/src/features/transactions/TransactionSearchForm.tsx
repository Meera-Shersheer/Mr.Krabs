import { useState } from "react";
import {
	validateAmountRange,
	validateDateRange,
	validateKeyword,
} from "../../lib/searchValidation";
import type { Category } from "../categories/types";
import type {
	TransactionSearchFilters,
	TransactionType,
} from "./types";

interface Props {
	categories: Category[];
	initialFilters: TransactionSearchFilters;
	onApply: (filters: TransactionSearchFilters) => void;
	onReset: () => void;
	busy?: boolean;
}

type AmountKey = "minAmount" | "maxAmount";

export function TransactionSearchForm({
	categories,
	initialFilters,
	onApply,
	onReset,
	busy = false,
}: Props) {
	const [draft, setDraft] = useState<TransactionSearchFilters>(initialFilters);
	const [error, setError] = useState<string | null>(null);

	const update = (patch: Partial<TransactionSearchFilters>) => {
		setDraft((current) => ({ ...current, ...patch }));
	};

	const setAmount = (key: AmountKey, value: string) => {
		if (!/^\d*\.?\d{0,2}$/.test(value)) return;
		setDraft((current) => ({ ...current, [key]: value }));
	};

	const handleSubmit = (event: React.FormEvent) => {
		event.preventDefault();

		const next = { ...draft, q: draft.q.trim() };
		const validationError =
			validateKeyword(next.q) ??
			validateDateRange(next.startDate, next.endDate) ??
			validateAmountRange(next.minAmount, next.maxAmount, "Amount");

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
			<h3>Search transactions</h3>

			<div>
				<label htmlFor="transaction-search-q">Keyword</label>
				<input
					id="transaction-search-q"
					value={draft.q}
					maxLength={100}
					placeholder="Description or category"
					onChange={(event) => update({ q: event.target.value })}
				/>
			</div>

			<div>
				<label htmlFor="transaction-search-start-date">From</label>
				<input
					id="transaction-search-start-date"
					type="date"
					value={draft.startDate}
					onChange={(event) => update({ startDate: event.target.value })}
				/>
			</div>

			<div>
				<label htmlFor="transaction-search-end-date">To</label>
				<input
					id="transaction-search-end-date"
					type="date"
					value={draft.endDate}
					onChange={(event) => update({ endDate: event.target.value })}
				/>
			</div>

			<div>
				<label htmlFor="transaction-search-category">Category</label>
				<select
					id="transaction-search-category"
					value={draft.categoryId ?? ""}
					onChange={(event) =>
						update({
							categoryId: event.target.value
								? Number(event.target.value)
								: null,
						})
					}
				>
					<option value="">All categories</option>
					{categories.map((category) => (
						<option key={category.id} value={category.id}>
							{category.name}
						</option>
					))}
				</select>
			</div>

			<div>
				<label htmlFor="transaction-search-type">Type</label>
				<select
					id="transaction-search-type"
					value={draft.type}
					onChange={(event) =>
						update({ type: event.target.value as TransactionType | "" })
					}
				>
					<option value="">Any type</option>
					<option value="Income">Income</option>
					<option value="Expense">Expense</option>
				</select>
			</div>

			<div>
				<label htmlFor="transaction-search-min-amount">Min amount</label>
				<input
					id="transaction-search-min-amount"
					type="number"
					min="0"
					step="0.01"
					value={draft.minAmount}
					onChange={(event) => setAmount("minAmount", event.target.value)}
				/>
			</div>

			<div>
				<label htmlFor="transaction-search-max-amount">Max amount</label>
				<input
					id="transaction-search-max-amount"
					type="number"
					min="0"
					step="0.01"
					value={draft.maxAmount}
					onChange={(event) => setAmount("maxAmount", event.target.value)}
				/>
			</div>

			<div>
				<label htmlFor="transaction-search-sort">Sort by</label>
				<select
					id="transaction-search-sort"
					value={draft.sort}
					onChange={(event) =>
						update({
							sort: event.target.value as TransactionSearchFilters["sort"],
						})
					}
				>
					<option value="date">Date</option>
					<option value="amount">Amount</option>
					<option value="name">Name</option>
				</select>
			</div>

			<div>
				<label htmlFor="transaction-search-direction">Direction</label>
				<select
					id="transaction-search-direction"
					value={draft.direction}
					onChange={(event) =>
						update({
							direction: event.target.value as TransactionSearchFilters["direction"],
						})
					}
				>
					<option value="desc">Descending</option>
					<option value="asc">Ascending</option>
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
