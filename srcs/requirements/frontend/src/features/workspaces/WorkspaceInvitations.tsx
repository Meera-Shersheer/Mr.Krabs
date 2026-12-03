import { useState } from "react";
import { formatDateTime } from "../../lib/format";
import { useWorkspaceInvitations } from "./useWorkspaceInvitations";
import type { Workspace } from "./types";

export function WorkspaceInvitations({ workspace }: { workspace: Workspace }) {
	const canManage = workspace.type === "Organization" && workspace.isOwner;
	const { sent, isLoading, error, invite, cancel } =
		useWorkspaceInvitations(workspace.id, canManage);

	const [email, setEmail] = useState("");
	const [isInviting, setIsInviting] = useState(false);
	const [formError, setFormError] = useState<string | null>(null);

	const handleInvite = async (e: React.FormEvent) => {
		e.preventDefault();
		setFormError(null);

		const trimmed = email.trim();
		if (!trimmed) {
			setFormError("Enter the email of a registered user.");
			return;
		}

		setIsInviting(true);
		const ok = await invite(trimmed);
		setIsInviting(false);
		if (ok) setEmail("");
	};

	return (
		<section>
			<h3>Invitations</h3>

			{isLoading && <p>Loading invitations...</p>}
			{error && <p style={{ color: "red" }}>{error}</p>}

			{canManage && (
				<>
					<h4>Invite someone to {workspace.name}</h4>
					<form onSubmit={handleInvite}>
						<div>
							<label htmlFor="invitee-email">Email</label>
							<input
								id="invitee-email"
								type="email"
								value={email}
								onChange={(e) => setEmail(e.target.value)}
							/>
						</div>
						{formError && <p style={{ color: "red" }}>{formError}</p>}
						<button type="submit" disabled={isInviting}>
							{isInviting ? "Sending..." : "Send invitation"}
						</button>
					</form>

					<h4>Sent invitations</h4>
					{sent.length === 0 && <p>No invitations sent.</p>}
					<ul>
						{sent.map((invitation) => (
							<li key={invitation.id}>
								{invitation.inviteeEmail} — {invitation.status} —{" "}
								{formatDateTime(invitation.createdAt)}
								{invitation.status === "Pending" && (
									<>
										{" "}
										<button
											type="button"
											onClick={() => cancel(invitation.id, invitation.rowVersion)}
										>
											Cancel
										</button>
									</>
								)}
							</li>
						))}
					</ul>
				</>
			)}
		</section>
	);
}
