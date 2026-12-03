import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { todayIso } from "../../lib/format";
import type { Category } from "../categories/types";
import type { Budget, CreateBudgetDto } from "./types";

interface Props {
	categories: Category[];
	onSubmit: (dto: CreateBudgetDto) => Promise<void>;
	initialValues?: Budget;
	submitLabel?: string;
	onCancel?: () => void;
}

export function BudgetForm({
	categories,
	onSubmit,
	initialValues,
	submitLabel = "Add budget",
	onCancel,
}: Props) {
	const [categoryName, setCategoryName] = useState(initialValues?.categoryName ?? "");
	const [monthlyLimit, setMonthlyLimit] = useState(
		initialValues ? String(initialValues.monthlyLimit) : ""
	);
	// The backend does not send the budget month back, so editing starts at the
	// current month and the user can pick the correct one.
	const [month, setMonth] = useState(todayIso().slice(0, 7));
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);

		if (!categoryName) {
			setError("Please pick a category.");
			return;
		}

		const limit = Number(monthlyLimit);
		if (Number.isNaN(limit) || limit <= 0) {
			setError("Monthly limit must be a number greater than 0.");
			return;
		}

		if (!month) {
			setError("Please pick a month.");
			return;
		}

		setIsSaving(true);
		try {
			await onSubmit({
				categoryName,
				monthlyLimit: limit,
				// Budgets are stored as the first day of the month.
				date: `${month}-01`,
			});
			if (!initialValues) {
				setCategoryName("");
				setMonthlyLimit("");
			}
		} catch (err) {
			setError(getFriendlyErrorMessage(err));
		} finally {
			setIsSaving(false);
		}
	};

	return (
		<form onSubmit={handleSubmit}>
			<div>
				<label htmlFor="budget-category">Category</label>
				<select
					id="budget-category"
					value={categoryName}
					onChange={(e) => setCategoryName(e.target.value)}
				>
					<option value="">Select a category</option>
					{categories.map((category) => (
						<option key={category.id} value={category.name}>
							{category.name}
						</option>
					))}
				</select>
			</div>

			<div>
				<label htmlFor="budget-limit">Monthly limit</label>
				<input
					id="budget-limit"
					type="number"
					step="0.01"
					value={monthlyLimit}
					onChange={(e) => setMonthlyLimit(e.target.value)}
				/>
			</div>

			<div>
				<label htmlFor="budget-month">Month</label>
				<input
					id="budget-month"
					type="month"
					value={month}
					onChange={(e) => setMonth(e.target.value)}
				/>
			</div>

			{categories.length === 0 && (
				<p>Create a category first — budgets always belong to a category.</p>
			)}

			{error && <p style={{ color: "red" }}>{error}</p>}

			<button type="submit" disabled={isSaving}>
				{isSaving ? "Saving..." : submitLabel}
			</button>
			{onCancel && (
				<button type="button" onClick={onCancel}>
					Cancel
				</button>
			)}
		</form>
	);
}
