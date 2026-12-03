import { useState } from "react";
import { useAuth } from "../auth/AuthContext";
import { getFriendlyErrorMessage } from "../../api/http";
import { formatDateOnly, formatMoney, todayLocalISO } from "../../lib/format";
import { canModify } from "../workspaces/permissions";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { useSavingGoalContributions } from "./useSavingGoals";
import type { SavingGoal } from "./types";

interface Props {
	workspaceId: number;
	goal: SavingGoal;
	/** Lets the page refresh the goal list after a contribution changes SavedAmount. */
	onChanged: () => Promise<void>;
}

export function SavingGoalContributions({ workspaceId, goal, onChanged }: Props) {
	const { user } = useAuth();
	const { workspace } = useWorkspace();
	const { contributions, isLoading, error, add, remove } =
		useSavingGoalContributions(workspaceId, goal.id);

	const [amount, setAmount] = useState("");
	const [date, setDate] = useState(todayLocalISO());
	const [isSaving, setIsSaving] = useState(false);
	const [formError, setFormError] = useState<string | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	const remaining = goal.targetAmount - goal.savedAmount;

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setFormError(null);

		const numericAmount = Number(amount);
		if (Number.isNaN(numericAmount) || numericAmount <= 0) {
			setFormError("Amount must be a number greater than 0.");
			return;
		}
		if (numericAmount > remaining) {
			setFormError(`The remaining amount is ${formatMoney(remaining)}.`);
			return;
		}
		if (!date) {
			setFormError("Please pick a date.");
			return;
		}
		if (date > todayLocalISO()) {
			setFormError("Contribution date cannot be in the future.");
			return;
		}

		const timeZoneId = Intl.DateTimeFormat().resolvedOptions().timeZone;
		if (!timeZoneId) {
			setFormError("Could not determine your time zone. Check your browser settings and try again.");
			return;
		}

		setIsSaving(true);
		try {
			await add({ amount: numericAmount, date, timeZoneId });
			setAmount("");
			await onChanged();
		} catch (err) {
			setFormError(getFriendlyErrorMessage(err));
		} finally {
			setIsSaving(false);
		}
	};

	const handleDelete = async (contributionId: number) => {
		if (!window.confirm("Delete this contribution?")) return;
		setActionError(null);
		try {
			await remove(contributionId);
			await onChanged();
		} catch (err) {
			setActionError(getFriendlyErrorMessage(err));
		}
	};

	return (
		<div style={{ marginLeft: "1rem", borderLeft: "2px solid #ddd", paddingLeft: "1rem" }}>
			<h4>Contributions to {goal.name}</h4>
			<p>
				Saved {formatMoney(goal.savedAmount)} of {formatMoney(goal.targetAmount)} (
				{formatMoney(remaining)} remaining)
			</p>

			{isLoading && <p>Loading contributions...</p>}
			{error && <p style={{ color: "red" }}>{error}</p>}
			{actionError && <p role="alert" style={{ color: "red" }}>{actionError}</p>}

			<ul>
				{contributions.map((contribution) => (
					<li key={contribution.id}>
						{formatMoney(contribution.amount)} by{" "}
						{contribution.createdByUserName || "a member"} on{" "}
						{formatDateOnly(contribution.date)}
						{workspace && canModify(contribution, user, workspace) && (
							<button type="button" onClick={() => handleDelete(contribution.id)}>
								Delete
							</button>
						)}
					</li>
				))}
			</ul>

			{remaining > 0 ? (
				<form onSubmit={handleSubmit}>
					<div>
						<label htmlFor={`contribution-amount-${goal.id}`}>Amount</label>
						<input
							id={`contribution-amount-${goal.id}`}
							type="number"
							step="0.01"
							value={amount}
							onChange={(e) => {
								const value = e.target.value;
								if (/^\d*\.?\d{0,2}$/.test(value)) setAmount(value);
							}}
						/>
					</div>
					<div>
						<label htmlFor={`contribution-date-${goal.id}`}>Date</label>
						<input
							id={`contribution-date-${goal.id}`}
							type="date"
							max={todayLocalISO()}
							value={date}
							onChange={(e) => setDate(e.target.value)}
						/>
					</div>

					{formError && <p style={{ color: "red" }}>{formError}</p>}

					<button type="submit" disabled={isSaving}>
						{isSaving ? "Adding..." : "Add contribution"}
					</button>
				</form>
			) : (
				<p>This goal is fully funded. 🎉</p>
			)}
		</div>
	);
}
