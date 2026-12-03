import { useState } from "react";
import { formatDateTime } from "../../lib/format";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { useWorkspaceInvitations } from "../workspaces/useWorkspaceInvitations";

export function InvitationsPage() {
	const { refresh: refreshWorkspaces } = useWorkspace();
	const {
		received: invitations,
		isLoading,
		error,
		accept,
		decline,
	} = useWorkspaceInvitations(null, false, true);
	const [actionId, setActionId] = useState<number | null>(null);

	const handleAccept = async (id: number, rowVersion: string) => {
		setActionId(id);
		try {
			if (await accept(id, rowVersion)) await refreshWorkspaces();
		} finally {
			setActionId(null);
		}
	};

	const handleDecline = async (id: number, rowVersion: string) => {
		setActionId(id);
		try {
			await decline(id, rowVersion);
		} finally {
			setActionId(null);
		}
	};

	return (
		<div>
			<h2>Invitations</h2>
			{isLoading && <p>Loading invitations...</p>}
			{error && <p role="alert" style={{ color: "red" }}>{error}</p>}
			{!isLoading && invitations.length === 0 && (
				<p>No workspace invitations.</p>
			)}
			<ul>
				{invitations.map((invitation) => (
					<li key={invitation.id}>
						<strong>{invitation.workspaceName}</strong> — invited by{" "}
						{invitation.inviterName || "a member"} — {invitation.status} —{" "}
						{formatDateTime(invitation.createdAt)}
						{invitation.status === "Pending" && (
							<>
								{" "}
								<button
									type="button"
									disabled={actionId !== null}
									onClick={() => void handleAccept(invitation.id, invitation.rowVersion)}
								>
									{actionId === invitation.id ? "Processing..." : "Accept"}
								</button>{" "}
								<button
									type="button"
									disabled={actionId !== null}
									onClick={() => void handleDecline(invitation.id, invitation.rowVersion)}
								>
									Reject
								</button>
							</>
						)}
					</li>
				))}
			</ul>
		</div>
	);
}
