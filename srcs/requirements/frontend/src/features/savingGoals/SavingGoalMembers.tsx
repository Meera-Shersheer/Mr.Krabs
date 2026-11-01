import { useCallback, useEffect, useState } from "react";
import { useAuth } from "../auth/AuthContext";
import { savingGoalService } from "./savingGoalService";
import type { SavingGoal, SavingGoalMember } from "./types";

export function SavingGoalMembers({ goal }: { goal: SavingGoal }) {
	const { user } = useAuth();
	const [members, setMembers] = useState<SavingGoalMember[]>([]);
	const [isLoading, setIsLoading] = useState(true);
	const [email, setEmail] = useState("");
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const load = useCallback(async () => {
		try {
			setMembers(await savingGoalService.getMembers(goal.id));
		} catch (e) {
			setError(e instanceof Error ? e.message : "Could not load members");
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

		const trimmed = email.trim();
		if (!/^\S+@\S+\.\S+$/.test(trimmed)) {
			setError("Please enter a valid email address.");
			return;
		}

		setIsSaving(true);
		try {
			await savingGoalService.addMember(goal.id, { email: trimmed });
			setEmail("");
			await load();
		} catch (err) {
			setError(err instanceof Error ? err.message : "Could not add the member");
		} finally {
			setIsSaving(false);
		}
	};

	const handleRemove = async (member: SavingGoalMember) => {
		if (!window.confirm(`Remove ${member.email} from this goal?`)) return;
		setError(null);
		try {
			await savingGoalService.removeMember(goal.id, member.userId);
			await load();
		} catch (err) {
			setError(err instanceof Error ? err.message : "Could not remove the member");
		}
	};

	return (
		<div>
			<h4>Members</h4>
			{isLoading && <p>Loading...</p>}

			<ul>
				{members.map((m) => (
					<li key={m.userId}>
						{m.name || m.email} ({m.email}){m.isOwner && " - owner"}
						{goal.isOwner && m.userId !== user?.id && (
							<button type="button" onClick={() => handleRemove(m)}>
								Remove
							</button>
						)}
					</li>
				))}
			</ul>

			{goal.isOwner && (
				<form onSubmit={handleAdd}>
					<input
						type="email"
						placeholder="Email of the person to add"
						value={email}
						onChange={(e) => setEmail(e.target.value)}
					/>
					<button type="submit" disabled={isSaving}>
						{isSaving ? "Adding..." : "Add member"}
					</button>
				</form>
			)}

			{error && <p style={{ color: "red" }}>{error}</p>}
		</div>
	);
}