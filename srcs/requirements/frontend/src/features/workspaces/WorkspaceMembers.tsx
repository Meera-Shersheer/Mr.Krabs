import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { formatDateTime } from "../../lib/format";
import { useAuth } from "../auth/AuthContext";
import { useWorkspace } from "./WorkspaceContext";
import { useWorkspaceMembers } from "./useWorkspaceMembers";
import type { Workspace } from "./types";

export function WorkspaceMembers({ workspace }: { workspace: Workspace }) {
	const { user } = useAuth();
	const { personalWorkspace, refresh: refreshWorkspaces } = useWorkspace();
	const navigate = useNavigate();
	const { members, isLoading, error, transferOwnership, remove, leave } =
		useWorkspaceMembers(workspace.id);
	const [busy, setBusy] = useState<string | null>(null);

	const isOrganization = workspace.type === "Organization";
	const isOwner = isOrganization && workspace.isOwner;

	const handleTransfer = async (userId: string) => {
		if (!window.confirm("Make this member the new owner? You will become a regular member.")) {
			return;
		}
		const currentOwner = members.find((member) => member.userId === user?.id);
		const newOwner = members.find((member) => member.userId === userId);
		if (!currentOwner || !newOwner) return;
		setBusy(userId);
		const ok = await transferOwnership(
			userId,
			currentOwner.rowVersion,
			newOwner.rowVersion
		);
		setBusy(null);
		// The current user's role changed, so refresh the workspace context too.
		if (ok) await refreshWorkspaces();
	};

	const handleRemove = async (userId: string) => {
		if (!window.confirm("Remove this member from the workspace?")) return;
		const member = members.find((item) => item.userId === userId);
		if (!member) return;
		setBusy(userId);
		await remove(userId, member.rowVersion);
		setBusy(null);
	};

	const handleLeave = async () => {
		if (!window.confirm(`Leave "${workspace.name}"?`)) return;
		const membership = members.find((member) => member.userId === user?.id);
		if (!membership) return;
		setBusy("me");
		const ok = await leave(membership.rowVersion);
		setBusy(null);
		// After leaving, the workspace list no longer contains this workspace.
		if (ok) {
			await refreshWorkspaces();
			navigate(
				personalWorkspace
					? `/workspaces/${personalWorkspace.id}/dashboard`
					: "/",
				{ replace: true }
			);
		}
	};

	return (
		<section>
			<h3>Members of {workspace.name}</h3>

			{isLoading && <p>Loading members...</p>}
			{error && <p style={{ color: "red" }}>{error}</p>}

			<ul>
				{members.map((member) => (
					<li key={member.id}>
						{member.name ? `${member.name} (${member.email})` : member.email} —{" "}
						{member.role} — joined {formatDateTime(member.joinedAt)}
						{member.userId === user?.id && " (you)"}
						{isOwner && member.role === "Member" && (
							<>
								{" "}
								<button
									type="button"
									disabled={busy === member.userId}
									onClick={() => handleTransfer(member.userId)}
								>
									Make owner
								</button>
								<button
									type="button"
									disabled={busy === member.userId}
									onClick={() => handleRemove(member.userId)}
								>
									Remove
								</button>
							</>
						)}
					</li>
				))}
			</ul>

			{members.length === 0 && !isLoading && <p>No members found.</p>}

			{isOrganization && !isOwner && (
				<button
					type="button"
					disabled={busy === "me" || !members.some((member) => member.userId === user?.id)}
					onClick={handleLeave}
				>
					Leave workspace
				</button>
			)}
		</section>
	);
}
