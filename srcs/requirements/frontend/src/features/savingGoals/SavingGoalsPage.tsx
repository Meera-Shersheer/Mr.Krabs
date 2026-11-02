import { useState } from "react";
import { useSavingGoals } from "./useSavingGoals";
import { SavingGoalForm } from "./SavingGoalForm";
import { SavingGoalItem } from "./SavingGoalItem";
import type { SavingGoal, CreateSavingGoalDto } from "./types";

export function SavingGoalsPage() {
	const { goals, isLoading, error, create, update, remove, refresh } = useSavingGoals();
	const [editing, setEditing] = useState<SavingGoal | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	const handleUpdate = async (dto: CreateSavingGoalDto) => {
		if (!editing) return;
		await update(editing.id, {
			name: dto.name,
			targetAmount: dto.targetAmount,
		});
		setEditing(null);
	};

	const handleDelete = async (goal: SavingGoal) => {
		if (!window.confirm(`Delete "${goal.name}"?`)) return;
		setActionError(null);
		try {
			await remove(goal.id);
			if (editing?.id === goal.id) setEditing(null);
		} catch (err) {
			setActionError(err instanceof Error ? err.message : "Could not delete the goal");
		}
	};

	return (
		<div>
			{editing ? (
				<>
					<h2>Edit goal</h2>
					<SavingGoalForm
						key={editing.id}
						initialValues={editing}
						onSubmit={handleUpdate}
						submitLabel="Save changes"
						onCancel={() => setEditing(null)}
					/>
				</>
			) : (
				<>
					<h2>New saving goal</h2>
					<SavingGoalForm onSubmit={create} />
				</>
			)}

			<h2>My saving goals</h2>
			{isLoading && <p>Loading...</p>}
			{error && <p style={{ color: "red" }}>Error: {error}</p>}
			{actionError && <p style={{ color: "red" }}>{actionError}</p>}

			{!isLoading && !error && goals.length === 0 && (
				<p>You don't have any saving goals yet.</p>
			)}

			<ul>
				{goals.map((goal) => (
					<SavingGoalItem
						key={goal.id}
						goal={goal}
						onEdit={setEditing}
						onDelete={handleDelete}
						onChanged={refresh}
					/>
				))}
			</ul>
		</div>
	);
}