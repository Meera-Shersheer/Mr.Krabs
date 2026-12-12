import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { Alert, Button, Field, Input, Select } from "../../components/ui/Primitives";
import { todayLocalISO } from "../../lib/format";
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
	const [month, setMonth] = useState(
		initialValues?.date.slice(0, 7) ?? todayLocalISO().slice(0, 7)
	);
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
		<form onSubmit={handleSubmit} className="space-y-4">
			<div className="grid gap-4 sm:grid-cols-3">
				<Field label="Category" htmlFor="budget-category">
					<Select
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
					</Select>
				</Field>

				<Field label="Monthly limit" htmlFor="budget-limit">
					<Input
						id="budget-limit"
						type="number"
						step="0.01"
						value={monthlyLimit}
						onChange={(e) => {
							const value = e.target.value;
							if (/^\d*\.?\d{0,2}$/.test(value)) setMonthlyLimit(value);
						}}
						placeholder="0.00"
					/>
				</Field>

				<Field label="Month" htmlFor="budget-month">
					<Input
						id="budget-month"
						type="month"
						value={month}
						onChange={(e) => setMonth(e.target.value)}
					/>
				</Field>
			</div>

			{categories.length === 0 && (
				<Alert tone="warning">
					Create a category first — budgets always belong to a category.
				</Alert>
			)}

			{error && <Alert tone="error">{error}</Alert>}

			<div className="flex flex-wrap gap-2">
				<Button type="submit" isLoading={isSaving} disabled={categories.length === 0}>
					{isSaving ? "Saving..." : submitLabel}
				</Button>
				{onCancel && (
					<Button type="button" variant="secondary" onClick={onCancel}>
						Cancel
					</Button>
				)}
			</div>
		</form>
	);
}
