import { useState } from "react";
import {
	validateAmountRange,
	validateDateRange,
	validateKeyword,
	validateMonthRange,
} from "../../lib/searchValidation";
import { Alert, Button, Field, Input, Select } from "../../components/ui/Primitives";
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

	const dateRangeError = validateDateRange(draft.startMonth, draft.endMonth);

	const handleSubmit = (event: React.FormEvent) => {
		event.preventDefault();

		const next = { ...draft, q: draft.q.trim() };
		const validationError =
			validateKeyword(next.q) ??
			dateRangeError ??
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
			setError(validationError === dateRangeError ? null : validationError);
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
					Find budgets by category, month, limit, spend or status.
				</p>
			</div>

			<div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
				<Field label="Keyword" htmlFor="budget-search-q">
					<Input
						id="budget-search-q"
						value={draft.q}
						maxLength={100}
						placeholder="Category name"
						onChange={(event) => update({ q: event.target.value })}
					/>
				</Field>

				<Field label="Category" htmlFor="budget-search-category">
					<Select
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
					</Select>
				</Field>

				<Field label="Month" htmlFor="budget-search-month">
					<Input
						id="budget-search-month"
						type="month"
						value={draft.month}
						onChange={(event) => update({ month: event.target.value })}
					/>
				</Field>

				<Field label="From month" htmlFor="budget-search-start-month">
					<Input
						id="budget-search-start-month"
						type="month"
						value={draft.startMonth}
						onChange={(event) => {
							setError(null);
							update({ startMonth: event.target.value });
						}}
					/>
				</Field>

				<Field label="To month" htmlFor="budget-search-end-month">
					<Input
						id="budget-search-end-month"
						type="month"
						value={draft.endMonth}
						onChange={(event) => {
							setError(null);
							update({ endMonth: event.target.value });
						}}
					/>
				</Field>
				<div className="sm:col-span-2 lg:col-span-2 flex flex-wrap items-center gap-2">
					<Button
						type="button"
						variant="ghost"
						size="sm"
						onClick={() => update({ startMonth: "", endMonth: "" })}
						disabled={busy}
					>
						Clear month range
					</Button>
					{dateRangeError && (
						<p role="alert" className="text-sm text-danger-700">
							{dateRangeError}
						</p>
					)}
				</div>

				<Field label="Min monthly limit" htmlFor="budget-search-min-limit">
					<Input
						id="budget-search-min-limit"
						type="number"
						min="0"
						step="0.01"
						value={draft.minLimit}
						onChange={(event) => setAmount("minLimit", event.target.value)}
					/>
				</Field>

				<Field label="Max monthly limit" htmlFor="budget-search-max-limit">
					<Input
						id="budget-search-max-limit"
						type="number"
						min="0"
						step="0.01"
						value={draft.maxLimit}
						onChange={(event) => setAmount("maxLimit", event.target.value)}
					/>
				</Field>

				<Field label="Min spent" htmlFor="budget-search-min-spent">
					<Input
						id="budget-search-min-spent"
						type="number"
						min="0"
						step="0.01"
						value={draft.minSpent}
						onChange={(event) => setAmount("minSpent", event.target.value)}
					/>
				</Field>

				<Field label="Max spent" htmlFor="budget-search-max-spent">
					<Input
						id="budget-search-max-spent"
						type="number"
						min="0"
						step="0.01"
						value={draft.maxSpent}
						onChange={(event) => setAmount("maxSpent", event.target.value)}
					/>
				</Field>

				<Field label="Min remaining amount" htmlFor="budget-search-min-remaining">
					<Input
						id="budget-search-min-remaining"
						type="number"
						step="0.01"
						value={draft.minRemainingAmount}
						onChange={(event) =>
							setSignedAmount("minRemainingAmount", event.target.value)
						}
					/>
				</Field>

				<Field label="Max remaining amount" htmlFor="budget-search-max-remaining">
					<Input
						id="budget-search-max-remaining"
						type="number"
						step="0.01"
						value={draft.maxRemainingAmount}
						onChange={(event) =>
							setSignedAmount("maxRemainingAmount", event.target.value)
						}
					/>
				</Field>

				<Field label="Status" htmlFor="budget-search-status">
					<Select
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
					</Select>
				</Field>

				<Field label="Sort by" htmlFor="budget-search-sort">
					<Select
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
					</Select>
				</Field>

				<Field label="Direction" htmlFor="budget-search-direction">
					<Select
						id="budget-search-direction"
						value={draft.direction}
						onChange={(event) =>
							update({
								direction: event.target
									.value as BudgetSearchFilters["direction"],
							})
						}
					>
						<option value="desc">Descending</option>
						<option value="asc">Ascending</option>
					</Select>
				</Field>
			</div>

			<p className="text-xs text-ink-500">
				Use either one month or a month range, not both.
			</p>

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
