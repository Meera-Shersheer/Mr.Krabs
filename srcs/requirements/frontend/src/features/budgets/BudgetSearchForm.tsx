import { useState } from "react";
import {
	validateAmountRange,
	validateKeyword,
	validateMonthRange,
} from "../../lib/searchValidation";
import type { Category } from "../categories/types";
import type { BudgetSearchFilters } from "./types";

interface Props {
	categories: Category[];
	initialFilters: BudgetSearchFilters;
	onApply: (filters: BudgetSearchFilters) => void;
	onReset: () => void;
	busy?: boolean;
}

type AmountKey = "minLimit" | "maxLimit" | "minSpent" | "maxSpent";
type SignedAmountKey = "minRemainingAmount" | "maxRemainingAmount";

export function BudgetSearchForm({
	categories,
	initialFilters,
	onApply,
	onReset,
	busy = false,
}: Props) {
	const [draft, setDraft] = useState<BudgetSearchFilters>(initialFilters);
	const [error, setError] = useState<string | null>(null);

	const update = (patch: Partial<BudgetSearchFilters>) => {
		setDraft((current) => ({ ...current, ...patch }));
	};

	const setAmount = (key: AmountKey, value: string) => {
		if (!/^\d*\.?\d{0,2}$/.test(value)) return;
		setDraft((current) => ({ ...current, [key]: value }));
	};

	const setSignedAmount = (key: SignedAmountKey, value: string) => {
		if (!/^-?\d*\.?\d{0,2}$/.test(value)) return;
		setDraft((current) => ({ ...current, [key]: value }));
	};

	const handleSubmit = (event: React.FormEvent) => {
		event.preventDefault();

		const next = { ...draft, q: draft.q.trim() };
		const validationError =
			validateKeyword(next.q) ??
			validateMonthRange(next.month, next.startMonth, next.endMonth) ??
			validateAmountRange(next.minLimit, next.maxLimit, "Monthly limit") ??
			validateAmountRange(next.minSpent, next.maxSpent, "Amount spent") ??
			validateAmountRange(
				next.minRemainingAmount,
				next.maxRemainingAmount,
				"Remaining amount",
				{ allowNegative: true }
			);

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
			<h3>Search budgets</h3>

			<div>
				<label htmlFor="budget-search-q">Keyword</label>
				<input
					id="budget-search-q"
					value={draft.q}
					maxLength={100}
					placeholder="Category name"
					onChange={(event) => update({ q: event.target.value })}
				/>
			</div>

			<div>
				<label htmlFor="budget-search-category">Category</label>
				<select
					id="budget-search-category"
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
				<label htmlFor="budget-search-month">Month</label>
				<input
					id="budget-search-month"
					type="month"
					value={draft.month}
					onChange={(event) => update({ month: event.target.value })}
				/>
			</div>

			<div>
				<label htmlFor="budget-search-start-month">From month</label>
				<input
					id="budget-search-start-month"
					type="month"
					value={draft.startMonth}
					onChange={(event) => update({ startMonth: event.target.value })}
				/>
			</div>

			<div>
				<label htmlFor="budget-search-end-month">To month</label>
				<input
					id="budget-search-end-month"
					type="month"
					value={draft.endMonth}
					onChange={(event) => update({ endMonth: event.target.value })}
				/>
			</div>

			<p>Use either one month or a month range, not both.</p>

			<div>
				<label htmlFor="budget-search-min-limit">Min monthly limit</label>
				<input
					id="budget-search-min-limit"
					type="number"
					min="0"
					step="0.01"
					value={draft.minLimit}
					onChange={(event) => setAmount("minLimit", event.target.value)}
				/>
			</div>

			<div>
				<label htmlFor="budget-search-max-limit">Max monthly limit</label>
				<input
					id="budget-search-max-limit"
					type="number"
					min="0"
					step="0.01"
					value={draft.maxLimit}
					onChange={(event) => setAmount("maxLimit", event.target.value)}
				/>
			</div>

			<div>
				<label htmlFor="budget-search-min-spent">Min spent</label>
				<input
					id="budget-search-min-spent"
					type="number"
					min="0"
					step="0.01"
					value={draft.minSpent}
					onChange={(event) => setAmount("minSpent", event.target.value)}
				/>
			</div>

			<div>
				<label htmlFor="budget-search-max-spent">Max spent</label>
				<input
					id="budget-search-max-spent"
					type="number"
					min="0"
					step="0.01"
					value={draft.maxSpent}
					onChange={(event) => setAmount("maxSpent", event.target.value)}
				/>
			</div>

			<div>
				<label htmlFor="budget-search-min-remaining">Min remaining amount</label>
				<input
					id="budget-search-min-remaining"
					type="number"
					step="0.01"
					value={draft.minRemainingAmount}
					onChange={(event) =>
						setSignedAmount("minRemainingAmount", event.target.value)
					}
				/>
			</div>

			<div>
				<label htmlFor="budget-search-max-remaining">Max remaining amount</label>
				<input
					id="budget-search-max-remaining"
					type="number"
					step="0.01"
					value={draft.maxRemainingAmount}
					onChange={(event) =>
						setSignedAmount("maxRemainingAmount", event.target.value)
					}
				/>
			</div>

			<div>
				<label htmlFor="budget-search-status">Status</label>
				<select
					id="budget-search-status"
					value={draft.status}
					onChange={(event) =>
						update({
							status: event.target.value as BudgetSearchFilters["status"],
						})
					}
				>
					<option value="">Any status</option>
					<option value="onTrack">On track</option>
					<option value="overspent">Overspent</option>
				</select>
			</div>

			<div>
				<label htmlFor="budget-search-sort">Sort by</label>
				<select
					id="budget-search-sort"
					value={draft.sort}
					onChange={(event) =>
						update({ sort: event.target.value as BudgetSearchFilters["sort"] })
					}
				>
					<option value="month">Month</option>
					<option value="categoryName">Category</option>
					<option value="limit">Monthly limit</option>
					<option value="spent">Amount spent</option>
					<option value="remainingAmount">Remaining amount</option>
					<option value="usagePercentage">Usage %</option>
				</select>
			</div>

			<div>
				<label htmlFor="budget-search-direction">Direction</label>
				<select
					id="budget-search-direction"
					value={draft.direction}
					onChange={(event) =>
						update({
							direction: event.target.value as BudgetSearchFilters["direction"],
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
