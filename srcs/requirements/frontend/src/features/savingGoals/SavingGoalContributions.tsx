import { useState } from "react";
import { useAuth } from "../auth/useAuth";
import { getFriendlyErrorMessage } from "../../api/http";
import {
	Alert,
	Badge,
	Button,
	Card,
	Field,
	Input,
	ProgressBar,
} from "../../components/ui/Primitives";
import { SkeletonList } from "../../components/ui/Skeletons";
import { formatDateOnly, formatMoney, todayLocalISO } from "../../lib/format";
import { canModify } from "../workspaces/permissions";
import { useWorkspace } from "../workspaces/useWorkspace";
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
	const progress =
		goal.targetAmount > 0 ? (goal.savedAmount / goal.targetAmount) * 100 : 0;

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
			setFormError(
				"Could not determine your time zone. Check your browser settings and try again."
			);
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
		<Card className="border-info-100 bg-info-50/30">
			<div className="flex flex-wrap items-start justify-between gap-3">
				<div>
					<h2 className="text-lg">Contributions to {goal.name}</h2>
					<p className="mt-1 text-sm text-ink-500">
						Saved {formatMoney(goal.savedAmount)} of{" "}
						{formatMoney(goal.targetAmount)} ({formatMoney(remaining)} remaining)
					</p>
				</div>
				<Badge tone={remaining > 0 ? "info" : "success"}>
					{remaining > 0 ? "In progress" : "Fully funded"}
				</Badge>
			</div>

			<ProgressBar className="mt-4" value={progress} label="Saved" />

			{isLoading && <SkeletonList rows={3} className="mt-4" />}
			{error && (
				<Alert tone="error" className="mt-4">
					{error}
				</Alert>
			)}
			{actionError && (
				<Alert tone="error" className="mt-4">
					{actionError}
				</Alert>
			)}

			{!isLoading && contributions.length > 0 && (
				<ul className="mt-4 divide-y divide-ink-100 overflow-hidden rounded-xl border border-ink-100 bg-white">
					{contributions.map((contribution) => (
						<li
							key={contribution.id}
							className="flex flex-wrap items-center justify-between gap-2 p-3"
						>
							<div>
								<p className="font-semibold tabular-nums text-money-700">
									{formatMoney(contribution.amount)}
								</p>
								<p className="text-xs text-ink-500">
									by {contribution.createdByUserName || "a member"} on{" "}
									{formatDateOnly(contribution.date)}
								</p>
							</div>
							{workspace && canModify(contribution, user, workspace) && (
								<Button
									type="button"
									variant="danger"
									size="sm"
									onClick={() => handleDelete(contribution.id)}
								>
									Delete
								</Button>
							)}
						</li>
					))}
				</ul>
			)}

			{!isLoading && contributions.length === 0 && !error && (
				<p className="mt-4 rounded-xl border border-dashed border-ink-200 bg-white/70 p-4 text-sm text-ink-500">
					No contributions yet. Add the first one below.
				</p>
			)}

			{remaining > 0 ? (
				<form onSubmit={handleSubmit} className="mt-5 space-y-3">
					<div className="grid gap-3 sm:grid-cols-2">
						<Field
							label="Amount"
							htmlFor={`contribution-amount-${goal.id}`}
						>
							<Input
								id={`contribution-amount-${goal.id}`}
								type="number"
								step="0.01"
								value={amount}
								onChange={(e) => {
									const value = e.target.value;
									if (/^\d*\.?\d{0,2}$/.test(value)) setAmount(value);
								}}
								placeholder="0.00"
							/>
						</Field>
						<Field label="Date" htmlFor={`contribution-date-${goal.id}`}>
							<Input
								id={`contribution-date-${goal.id}`}
								type="date"
								max={todayLocalISO()}
								value={date}
								onChange={(e) => setDate(e.target.value)}
							/>
						</Field>
					</div>

					{formError && <Alert tone="error">{formError}</Alert>}

					<Button type="submit" isLoading={isSaving}>
						{isSaving ? "Adding..." : "Add contribution"}
					</Button>
				</form>
			) : (
				<Alert tone="success" className="mt-5">
					This goal is fully funded. 🎉
				</Alert>
			)}
		</Card>
	);
}
