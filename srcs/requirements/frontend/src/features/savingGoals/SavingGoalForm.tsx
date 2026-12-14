import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { Alert, Button, Field, Input } from "../../components/ui/Primitives";
import type { SavingGoal, CreateSavingGoalDto } from "./types";

interface Props {
	onSubmit: (dto: CreateSavingGoalDto) => Promise<void>;
	initialValues?: SavingGoal;
	submitLabel?: string;
	onCancel?: () => void;
}

export function SavingGoalForm({
	onSubmit,
	initialValues,
	submitLabel = "Add saving goal",
	onCancel,
}: Props) {
	const [name, setName] = useState(initialValues?.name ?? "");
	const [targetAmount, setTargetAmount] = useState(
		initialValues ? String(initialValues.targetAmount) : ""
	);
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);

		const trimmed = name.trim();
		if (trimmed.length < 2 || trimmed.length > 100) {
			setError("Goal name must be between 2 and 100 characters.");
			return;
		}

		const target = Number(targetAmount);
		if (Number.isNaN(target) || target <= 0) {
			setError("Target amount must be a number greater than 0.");
			return;
		}

		if (initialValues && target < initialValues.savedAmount) {
			setError("Target amount cannot be less than the amount already saved.");
			return;
		}

		setIsSaving(true);
		try {
			await onSubmit({ name: trimmed, targetAmount: target });
			if (!initialValues) {
				setName("");
				setTargetAmount("");
			}
		} catch (err) {
			setError(getFriendlyErrorMessage(err));
		} finally {
			setIsSaving(false);
		}
	};

	return (
		<form onSubmit={handleSubmit} className="space-y-4">
			<div className="grid gap-4 sm:grid-cols-2">
				<Field label="Name" htmlFor="goal-name">
					<Input
						id="goal-name"
						value={name}
						onChange={(e) => setName(e.target.value)}
						placeholder="New boat for the Krusty Krab"
					/>
				</Field>

				<Field label="Target amount" htmlFor="goal-target">
					<Input
						id="goal-target"
						type="number"
						step="0.01"
						value={targetAmount}
						onChange={(e) => {
							const value = e.target.value;
							if (/^\d*\.?\d{0,2}$/.test(value)) setTargetAmount(value);
						}}
						placeholder="0.00"
					/>
				</Field>
			</div>

			{error && <Alert tone="error">{error}</Alert>}

			<div className="flex flex-wrap gap-2">
				<Button type="submit" isLoading={isSaving}>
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
