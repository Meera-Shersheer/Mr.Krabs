import { useState } from "react";
import {
	validateAmountRange,
	validateDateRange,
	validateKeyword,
} from "../../lib/searchValidation";
import { Alert, Button, Field, Input, Select } from "../../components/ui/Primitives";
import type { Category } from "../categories/types";
import type { TransactionSearchFilters, TransactionType } from "./types";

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

	const dateRangeError = validateDateRange(draft.startDate, draft.endDate);

	const handleSubmit = (event: React.FormEvent) => {
		event.preventDefault();

		const next = { ...draft, q: draft.q.trim() };
		const validationError =
			validateKeyword(next.q) ??
			dateRangeError ??
			validateAmountRange(next.minAmount, next.maxAmount, "Amount");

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
					Find transactions by keyword, date, category, type or amount.
				</p>
			</div>

			<div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
				<Field label="Keyword" htmlFor="transaction-search-q">
					<Input
						id="transaction-search-q"
						value={draft.q}
						maxLength={100}
						placeholder="Description or category"
						onChange={(event) => update({ q: event.target.value })}
					/>
				</Field>

				<div className="col-span-full grid grid-cols-2 gap-4 sm:col-span-2 lg:col-span-2">
					<Field label="From" htmlFor="transaction-search-start-date">
						<Input
							id="transaction-search-start-date"
							type="date"
							value={draft.startDate}
							onChange={(event) => {
								setError(null);
								update({ startDate: event.target.value });
							}}
						/>
					</Field>

					<Field label="To" htmlFor="transaction-search-end-date">
						<Input
							id="transaction-search-end-date"
							type="date"
							value={draft.endDate}
							onChange={(event) => {
								setError(null);
								update({ endDate: event.target.value });
							}}
						/>
					</Field>

					<div className="col-span-2 flex flex-wrap items-center justify-between gap-2">
						{dateRangeError && (
							<p role="alert" className="text-sm text-danger-700">
								{dateRangeError}
							</p>
						)}
						<Button
							type="button"
							variant="ghost"
							size="sm"
							className="ml-auto"
							onClick={() => update({ startDate: "", endDate: "" })}
							disabled={busy}
						>
							Clear date range
						</Button>
					</div>
				</div>

				<Field label="Category" htmlFor="transaction-search-category">
					<Select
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
					</Select>
				</Field>

				<Field label="Type" htmlFor="transaction-search-type">
					<Select
						id="transaction-search-type"
						value={draft.type}
						onChange={(event) =>
							update({ type: event.target.value as TransactionType | "" })
						}
					>
						<option value="">Any type</option>
						<option value="Income">Income</option>
						<option value="Expense">Expense</option>
					</Select>
				</Field>

				<Field label="Min amount" htmlFor="transaction-search-min-amount">
					<Input
						id="transaction-search-min-amount"
						type="number"
						min="0"
						step="0.01"
						value={draft.minAmount}
						onChange={(event) => setAmount("minAmount", event.target.value)}
					/>
				</Field>

				<Field label="Max amount" htmlFor="transaction-search-max-amount">
					<Input
						id="transaction-search-max-amount"
						type="number"
						min="0"
						step="0.01"
						value={draft.maxAmount}
						onChange={(event) => setAmount("maxAmount", event.target.value)}
					/>
				</Field>

				<Field label="Sort by" htmlFor="transaction-search-sort">
					<Select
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
					</Select>
				</Field>

				<Field label="Direction" htmlFor="transaction-search-direction">
					<Select
						id="transaction-search-direction"
						value={draft.direction}
						onChange={(event) =>
							update({
								direction: event.target
									.value as TransactionSearchFilters["direction"],
							})
						}
					>
						<option value="desc">Descending</option>
						<option value="asc">Ascending</option>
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
