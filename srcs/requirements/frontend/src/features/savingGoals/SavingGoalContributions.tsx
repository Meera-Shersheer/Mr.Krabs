import { useCallback, useEffect, useState } from "react";
import { useAuth } from "../auth/AuthContext";
import { savingGoalService } from "./savingGoalService";
import type { SavingGoal, SavingGoalContribution } from "./types";

interface Props {
	goal: SavingGoal;
	onChanged: () => void; // tells the page to reload the goals
}

export function SavingGoalContributions({ goal, onChanged }: Props) {
	const { user } = useAuth();
	const [contributions, setContributions] = useState<SavingGoalContribution[]>([]);
	const [isLoading, setIsLoading] = useState(true);
	const [amount, setAmount] = useState("");
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const remaining = Math.max(0, goal.targetAmount - goal.savedAmount);

	const load = useCallback(async () => {
		try {
			setContributions(await savingGoalService.getContributions(goal.id));
		} catch (e) {
			setError(e instanceof Error ? e.message : "Could not load contributions");
		} finally {
			setIsLoading(false);
		}
	}, [goal.id]);

	useEffect(() => {
		load();
	}, [load]);

	const handleAdd = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);

		const numericAmount = Number(amount);
		if (Number.isNaN(numericAmount) || numericAmount < 0.01) {
			setError("Amount must be at least 0.01.");
			return;
		}
		if (numericAmount > remaining) {
			setError(`You can contribute at most ${remaining.toFixed(2)}.`);
			return;
		}

		setIsSaving(true);
		try {
			await savingGoalService.addContribution(goal.id, { amount: numericAmount });
			setAmount("");
			await load();
			onChanged();
		} catch (err) {
			setError(err instanceof Error ? err.message : "Could not add the contribution");
		} finally {
			setIsSaving(false);
		}
	};

	const handleRemove = async (c: SavingGoalContribution) => {
		if (!window.confirm(`Delete your contribution of ${c.amount}?`)) return;
		setError(null);
		try {
			await savingGoalService.removeContribution(goal.id, c.id);
			await load();
			onChanged();
		} catch (err) {
			setError(err instanceof Error ? err.message : "Could not delete the contribution");
		}
	};

	return (
		<div>
			<h4>Contributions</h4>

			{remaining > 0 ? (
				<form onSubmit={handleAdd}>
					<input
						type="number"
						step="0.01"
						placeholder={`Amount (up to ${remaining.toFixed(2)})`}
						value={amount}
						onChange={(e) => setAmount(e.target.value)}
					/>
					<button type="submit" disabled={isSaving}>
						{isSaving ? "Adding..." : "Contribute"}
					</button>
				</form>
			) : (
				<p>🎉 Goal reached!</p>
			)}

			{error && <p style={{ color: "red" }}>{error}</p>}
			{isLoading && <p>Loading...</p>}

			{!isLoading && contributions.length === 0 && <p>No contributions yet.</p>}

			<ul>
				{contributions.map((c) => (
					<li key={c.id}>
						{c.date} - {c.contributorName || "Unknown"} - {c.amount}
						{c.userId === user?.id && (
							<button type="button" onClick={() => handleRemove(c)}>
								Delete
							</button>
						)}
					</li>
				))}
			</ul>
		</div>
	);
}