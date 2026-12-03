import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { getFriendlyErrorMessage } from "../../api/http";
import { formatDateTime } from "../../lib/format";
import { useWorkspace } from "./WorkspaceContext";
import { useWorkspaces } from "./useWorkspaces";
import { WorkspaceForm } from "./WorkspaceForm";
import { WorkspaceInvitations } from "./WorkspaceInvitations";
import { WorkspaceMembers } from "./WorkspaceMembers";

export function WorkspacePage() {
	const { workspace, personalWorkspace, isLoading, error } = useWorkspace();
	const { update, remove } = useWorkspaces();
	const navigate = useNavigate();
	const [isEditing, setIsEditing] = useState(false);
	const [actionError, setActionError] = useState<string | null>(null);

	const handleUpdate = async ({ name }: { name: string }) => {
		if (!workspace) return;
		setActionError(null);
		await update(workspace.id, { name, rowVersion: workspace.rowVersion });
		setIsEditing(false);
	};

	const handleDelete = async () => {
		if (!workspace) return;
		if (!window.confirm(`Delete "${workspace.name}"? All of its data will be removed.`)) {
			return;
		}
		setActionError(null);
		try {
			await remove(workspace.id, workspace.rowVersion);
			if (personalWorkspace) {
				navigate(`/workspaces/${personalWorkspace.id}/dashboard`, {
				replace: true,
			});
			}
		} catch (e) {
			setActionError(getFriendlyErrorMessage(e));
		}
	};

	if (isLoading && !workspace) return <p>Loading workspace...</p>;
	if (error) return <p role="alert">Could not load workspaces: {error}</p>;
	if (!workspace) return <p>You don't have access to this workspace.</p>;

	return (
		<div>
			<h2>
				{workspace.name}{" "}
				{workspace.isOwner && !isEditing && (
					<button type="button" onClick={() => setIsEditing(true)}>
						Edit
					</button>
				)}
			</h2>
			<p>Type: {workspace.type}</p>
			<p>Created: {formatDateTime(workspace.createdAt)}</p>
			<p>Role: {workspace.isOwner ? "Owner" : "Member"}</p>

			{isEditing && (
				<WorkspaceForm
					key={workspace.id}
					initialValues={workspace}
					onSubmit={handleUpdate}
					submitLabel="Save changes"
					onCancel={() => setIsEditing(false)}
				/>
			)}

			{actionError && <p style={{ color: "red" }}>{actionError}</p>}
			{workspace.isOwner && workspace.type === "Organization" && (
				<button type="button" onClick={handleDelete}>
					Delete workspace
				</button>
			)}

			{workspace.type === "Organization" && (
				<>
					<WorkspaceMembers key={`members-${workspace.id}`} workspace={workspace} />
					<WorkspaceInvitations
						key={`invitations-${workspace.id}`}
						workspace={workspace}
					/>
				</>
			)}
		</div>
	);
}
