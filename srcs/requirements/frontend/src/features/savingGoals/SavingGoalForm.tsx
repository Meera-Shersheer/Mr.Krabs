import { useState } from "react";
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
	submitLabel = "Add goal",
	onCancel,
}: Props) {
	const isEditing = !!initialValues;

	const [name, setName] = useState(initialValues?.name ?? "");
	const [targetAmount, setTargetAmount] = useState(
		initialValues ? String(initialValues.targetAmount) : ""
	);
	const [isShared, setIsShared] = useState(initialValues?.isShared ?? false);
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);

		const trimmedName = name.trim();
		if (trimmedName.length < 2 || trimmedName.length > 100) {
			setError("Name must be between 2 and 100 characters.");
			return;
		}

		const numericTarget = Number(targetAmount);
		if (Number.isNaN(numericTarget) || numericTarget < 0.01) {
			setError("Target amount must be at least 0.01.");
			return;
		}

		setIsSaving(true);
		try {
			await onSubmit({
				name: trimmedName,
				targetAmount: numericTarget,
				isShared,
			});

			// only clear the form when ADDING
			if (!isEditing) {
				setName("");
				setTargetAmount("");
				setIsShared(false);
			}
		} catch (err) {
			setError(err instanceof Error ? err.message : "Something went wrong");
		} finally {
			setIsSaving(false);
		}
	};

	return (
		<form onSubmit={handleSubmit}>
			<div>
				<label htmlFor="goalName">Name</label>
				<input
					id="goalName"
					value={name}
					onChange={(e) => setName(e.target.value)}
				/>
			</div>

			<div>
				<label htmlFor="goalTarget">Target amount</label>
				<input
					id="goalTarget"
					type="number"
					step="0.01"
					value={targetAmount}
					onChange={(e) => setTargetAmount(e.target.value)}
				/>
			</div>

			<div>
				<label>
					<input
						type="checkbox"
						checked={isShared}
						disabled={isEditing}
						onChange={(e) => setIsShared(e.target.checked)}
					/>{" "}
					Shared goal
				</label>
				{isEditing && <small> (can't be changed after creation)</small>}
			</div>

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