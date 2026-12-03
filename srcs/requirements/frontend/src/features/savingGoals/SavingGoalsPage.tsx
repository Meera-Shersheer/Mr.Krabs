import { useEffect, useState } from "react";
import { useAuth } from "../auth/AuthContext";
import { getFriendlyErrorMessage } from "../../api/http";
import { formatMoney } from "../../lib/format";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { canModify } from "../workspaces/permissions";
import { SavingGoalContributions } from "./SavingGoalContributions";
import { SavingGoalForm } from "./SavingGoalForm";
import { useSavingGoals } from "./useSavingGoals";
import type { CreateSavingGoalDto, SavingGoal } from "./types";

export function SavingGoalsPage() {
	const { user } = useAuth();
	const { workspace } = useWorkspace();
	const workspaceId = workspace?.id ?? null;
	const { goals, isLoading, error, refresh, create, update, remove } =
		useSavingGoals(workspaceId);

	const [editing, setEditing] = useState<SavingGoal | null>(null);
	const [selectedId, setSelectedId] = useState<number | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	// Editing/expanded state belongs to the old workspace; drop it on switch.
	useEffect(() => {
		setEditing(null);
		setSelectedId(null);
	}, [workspaceId]);

	if (!workspace) {
		return <p>Select a workspace to manage its saving goals.</p>;
	}

	const selectedGoal = goals.find((goal) => goal.id === selectedId) ?? null;

	const handleUpdate = async (dto: CreateSavingGoalDto) => {
		if (!editing) return;
		await update(editing.id, { ...dto, rowVersion: editing.rowVersion });
		setEditing(null);
	};

	const handleDelete = async (goal: SavingGoal) => {
		if (!window.confirm(`Delete saving goal "${goal.name}" and its contributions?`)) {
			return;
		}
		setActionError(null);
		try {
			await remove(goal.id, goal.rowVersion);
			if (selectedId === goal.id) setSelectedId(null);
		} catch (e) {
			setActionError(getFriendlyErrorMessage(e));
		}
	};

	return (
		<div>
			<h2>Saving goals — {workspace.name}</h2>

			<h3>{editing ? "Edit saving goal" : "Add saving goal"}</h3>
			{editing ? (
				<SavingGoalForm
					key={editing.id}
					initialValues={editing}
					onSubmit={handleUpdate}
					submitLabel="Save changes"
					onCancel={() => setEditing(null)}
				/>
			) : (
				<SavingGoalForm onSubmit={create} />
			)}

			<h3>Saving goals</h3>
			{isLoading && <p>Loading...</p>}
			{error && <p role="alert" style={{ color: "red" }}>{error}</p>}
			{actionError && <p role="alert" style={{ color: "red" }}>{actionError}</p>}

			<ul>
				{goals.map((goal) => {
					const progress = Math.min(
						100,
						Math.round((goal.savedAmount / goal.targetAmount) * 100)
					);
					return (
						<li key={goal.id}>
							<strong>{goal.name}</strong> — {formatMoney(goal.savedAmount)} /{" "}
							{formatMoney(goal.targetAmount)} ({progress}%)
							{canModify(goal, user, workspace) && (
								<>
									<button type="button" onClick={() => setEditing(goal)}>
										Edit
									</button>
									<button type="button" onClick={() => handleDelete(goal)}>
										Delete
									</button>
								</>
							)}
							<button
								type="button"
								onClick={() => setSelectedId(selectedId === goal.id ? null : goal.id)}
							>
								{selectedId === goal.id ? "Hide contributions" : "Contributions"}
							</button>
						</li>
					);
				})}
			</ul>

			{selectedGoal && (
				<SavingGoalContributions
					key={selectedGoal.id}
					workspaceId={workspace.id}
					goal={selectedGoal}
					onChanged={refresh}
				/>
			)}
		</div>
	);
}
