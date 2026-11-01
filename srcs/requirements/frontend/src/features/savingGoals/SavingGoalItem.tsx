import { useState } from "react";
import { SavingGoalMembers } from "./SavingGoalMembers";
import type { SavingGoal } from "./types";

interface Props {
	goal: SavingGoal;
	onEdit: (goal: SavingGoal) => void;
	onDelete: (goal: SavingGoal) => void;
}

export function SavingGoalItem({ goal, onEdit, onDelete }: Props) {
	const percent =
		goal.targetAmount > 0
			? Math.min(100, Math.round((goal.savedAmount / goal.targetAmount) * 100))
			: 0;

	const [showMembers, setShowMembers] = useState(false);

	return (
		<li>
			<strong>{goal.name}</strong>
			{goal.isShared && <span> (shared{goal.isOwner ? "" : " with you"})</span>}

			<div>
				{goal.savedAmount} / {goal.targetAmount} ({percent}%)
			</div>

			<progress value={goal.savedAmount} max={goal.targetAmount} />

			{goal.isOwner && (
				<div>
					<button type="button" onClick={() => onEdit(goal)}>
						Edit
					</button>
					<button type="button" onClick={() => onDelete(goal)}>
						Delete
					</button>
				</div>
			)}
			{goal.isShared && (
				<div>
					<button type="button" onClick={() => setShowMembers((v) => !v)}>
						{showMembers ? "Hide members" : "Members"}
					</button>
					{showMembers && <SavingGoalMembers goal={goal} />}
				</div>
			)}
		</li>
	);
}