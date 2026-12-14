import { useState } from "react";
import { validateAmountRange, validateKeyword } from "../../lib/searchValidation";
import { Alert, Button, Field, Input, Select } from "../../components/ui/Primitives";
import type { SavingGoalSearchFilters } from "./types";

interface Props {
	initialFilters: SavingGoalSearchFilters;
	onApply: (filters: SavingGoalSearchFilters) => void;
	onReset: () => void;
	busy?: boolean;
}

type AmountKey =
	| "minTargetAmount"
	| "maxTargetAmount"
	| "minSavedAmount"
	| "maxSavedAmount"
	| "minRemainingAmount"
	| "maxRemainingAmount"
	| "minCompletionPercentage"
	| "maxCompletionPercentage";

export function SavingGoalSearchForm({
	initialFilters,
	onApply,
	onReset,
	busy = false,
}: Props) {
	const [draft, setDraft] = useState<SavingGoalSearchFilters>(initialFilters);
	const [error, setError] = useState<string | null>(null);

	const update = (patch: Partial<SavingGoalSearchFilters>) => {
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
			validateAmountRange(
				next.minTargetAmount,
				next.maxTargetAmount,
				"Target amount"
			) ??
			validateAmountRange(next.minSavedAmount, next.maxSavedAmount, "Saved amount") ??
			validateAmountRange(
				next.minRemainingAmount,
				next.maxRemainingAmount,
				"Remaining amount"
			) ??
			validateAmountRange(
				next.minCompletionPercentage,
				next.maxCompletionPercentage,
				"Completion percentage",
				{ min: 0, max: 100 }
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
		<form onSubmit={handleSubmit} className="space-y-4">
			<div>
				<h2 className="text-lg">Search & filter</h2>
				<p className="mt-1 text-sm text-ink-500">
					Find saving goals by name, status, amount or progress.
				</p>
			</div>

			<div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
				<Field label="Keyword" htmlFor="saving-goal-search-q">
					<Input
						id="saving-goal-search-q"
						value={draft.q}
						maxLength={100}
						placeholder="Goal name"
						onChange={(event) => update({ q: event.target.value })}
					/>
				</Field>

				<Field label="Status" htmlFor="saving-goal-search-status">
					<Select
						id="saving-goal-search-status"
						value={draft.status}
						onChange={(event) =>
							update({
								status: event.target
									.value as SavingGoalSearchFilters["status"],
							})
						}
					>
						<option value="">Any status</option>
						<option value="active">Active</option>
						<option value="completed">Completed</option>
					</Select>
				</Field>

				<Field label="Min target amount" htmlFor="saving-goal-search-min-target">
					<Input
						id="saving-goal-search-min-target"
						type="number"
						min="0"
						step="0.01"
						value={draft.minTargetAmount}
						onChange={(event) =>
							setAmount("minTargetAmount", event.target.value)
						}
					/>
				</Field>

				<Field label="Max target amount" htmlFor="saving-goal-search-max-target">
					<Input
						id="saving-goal-search-max-target"
						type="number"
						min="0"
						step="0.01"
						value={draft.maxTargetAmount}
						onChange={(event) =>
							setAmount("maxTargetAmount", event.target.value)
						}
					/>
				</Field>

				<Field label="Min saved amount" htmlFor="saving-goal-search-min-saved">
					<Input
						id="saving-goal-search-min-saved"
						type="number"
						min="0"
						step="0.01"
						value={draft.minSavedAmount}
						onChange={(event) => setAmount("minSavedAmount", event.target.value)}
					/>
				</Field>

				<Field label="Max saved amount" htmlFor="saving-goal-search-max-saved">
					<Input
						id="saving-goal-search-max-saved"
						type="number"
						min="0"
						step="0.01"
						value={draft.maxSavedAmount}
						onChange={(event) => setAmount("maxSavedAmount", event.target.value)}
					/>
				</Field>

				<Field
					label="Min remaining amount"
					htmlFor="saving-goal-search-min-remaining"
				>
					<Input
						id="saving-goal-search-min-remaining"
						type="number"
						min="0"
						step="0.01"
						value={draft.minRemainingAmount}
						onChange={(event) =>
							setAmount("minRemainingAmount", event.target.value)
						}
					/>
				</Field>

				<Field
					label="Max remaining amount"
					htmlFor="saving-goal-search-max-remaining"
				>
					<Input
						id="saving-goal-search-max-remaining"
						type="number"
						min="0"
						step="0.01"
						value={draft.maxRemainingAmount}
						onChange={(event) =>
							setAmount("maxRemainingAmount", event.target.value)
						}
					/>
				</Field>

				<Field label="Min completion %" htmlFor="saving-goal-search-min-completion">
					<Input
						id="saving-goal-search-min-completion"
						type="number"
						min="0"
						max="100"
						step="0.01"
						value={draft.minCompletionPercentage}
						onChange={(event) =>
							setAmount("minCompletionPercentage", event.target.value)
						}
					/>
				</Field>

				<Field label="Max completion %" htmlFor="saving-goal-search-max-completion">
					<Input
						id="saving-goal-search-max-completion"
						type="number"
						min="0"
						max="100"
						step="0.01"
						value={draft.maxCompletionPercentage}
						onChange={(event) =>
							setAmount("maxCompletionPercentage", event.target.value)
						}
					/>
				</Field>

				<Field label="Sort by" htmlFor="saving-goal-search-sort">
					<Select
						id="saving-goal-search-sort"
						value={draft.sort}
						onChange={(event) =>
							update({
								sort: event.target
									.value as SavingGoalSearchFilters["sort"],
							})
						}
					>
						<option value="name">Name</option>
						<option value="targetAmount">Target amount</option>
						<option value="savedAmount">Saved amount</option>
						<option value="remainingAmount">Remaining amount</option>
						<option value="completionPercentage">Completion %</option>
					</Select>
				</Field>

				<Field label="Direction" htmlFor="saving-goal-search-direction">
					<Select
						id="saving-goal-search-direction"
						value={draft.direction}
						onChange={(event) =>
							update({
								direction: event.target
									.value as SavingGoalSearchFilters["direction"],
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
