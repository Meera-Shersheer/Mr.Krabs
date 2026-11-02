import { useState } from "react";
import { SavingGoalMembers } from "./SavingGoalMembers";
import { SavingGoalContributions } from "./SavingGoalContributions";
import type { SavingGoal } from "./types";

interface Props {
	goal: SavingGoal;
	onEdit: (goal: SavingGoal) => void;
	onDelete: (goal: SavingGoal) => void;
	onChanged: () => void;
}

export function SavingGoalItem({ goal, onEdit, onDelete, onChanged }: Props) {
	const [showMembers, setShowMembers] = useState(false);
	const [showContributions, setShowContributions] = useState(false);

	const percent =
		goal.targetAmount > 0
			? Math.min(100, Math.round((goal.savedAmount / goal.targetAmount) * 100))
			: 0;

	return (
		<li>
			<strong>{goal.name}</strong>
			{goal.isShared && <span> (shared{goal.isOwner ? "" : " with you"})</span>}

			<div>
				{goal.savedAmount} / {goal.targetAmount} ({percent}%)
			</div>

			<progress value={goal.savedAmount} max={goal.targetAmount} />

			<div>
				<button type="button" onClick={() => setShowContributions((v) => !v)}>
					{showContributions ? "Hide contributions" : "Contributions"}
				</button>

				{goal.isShared && (
					<button type="button" onClick={() => setShowMembers((v) => !v)}>
						{showMembers ? "Hide members" : "Members"}
					</button>
				)}

				{goal.isOwner && (
					<>
						<button type="button" onClick={() => onEdit(goal)}>
							Edit
						</button>
						<button type="button" onClick={() => onDelete(goal)}>
							Delete
						</button>
					</>
				)}
			</div>

			{showContributions && (
				<SavingGoalContributions goal={goal} onChanged={onChanged} />
			)}
			{showMembers && <SavingGoalMembers goal={goal} />}
		</li>
	);
}