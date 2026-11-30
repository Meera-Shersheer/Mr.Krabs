import { useState } from "react";
import { useWorkspace } from "./WorkspaceContext";
import { useWorkspaces } from "./useWorkspaces";
import { WorkspaceForm } from "./WorkspaceForm";
import { WorkspaceInvitations } from "./WorkspaceInvitations";
import { WorkspaceList } from "./WorkspaceList";
import { WorkspaceMembers } from "./WorkspaceMembers";
import type { CreateWorkspaceDto, Workspace } from "./types";

export function WorkspacePage() {
	const { workspace, workspaces, isLoading, error, selectWorkspace } = useWorkspace();
	const { create, update, remove } = useWorkspaces();
	const [editing, setEditing] = useState<Workspace | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	const handleCreate = async (dto: CreateWorkspaceDto) => {
		setActionError(null);
		await create(dto);
	};

	const handleUpdate = async (dto: CreateWorkspaceDto) => {
		if (!editing) return;
		await update(editing.id, { name: dto.name, rowVersion: editing.rowVersion });
		setEditing(null);
	};

	const handleDelete = async (target: Workspace) => {
		if (!window.confirm(`Delete "${target.name}"? All of its data will be removed.`)) {
			return;
		}
		setActionError(null);
		try {
			await remove(target.id, target.rowVersion);
		} catch (e) {
			setActionError(e instanceof Error ? e.message : "Something went wrong");
		}
	};

	return (
		<div>
			<h2>Workspaces</h2>

			{error && <p style={{ color: "red" }}>Error: {error}</p>}
			{isLoading && workspaces.length === 0 && <p>Loading workspaces...</p>}

			<h3>{editing ? "Rename workspace" : "Create an organization workspace"}</h3>
			{editing ? (
				<WorkspaceForm
					key={editing.id}
					initialValues={editing}
					onSubmit={handleUpdate}
					submitLabel="Save changes"
					onCancel={() => setEditing(null)}
				/>
			) : (
				<WorkspaceForm onSubmit={handleCreate} />
			)}

			{actionError && <p style={{ color: "red" }}>{actionError}</p>}

			<h3>Your workspaces</h3>
			<WorkspaceList
				workspaces={workspaces}
				currentId={workspace?.id ?? null}
				onSelect={selectWorkspace}
				onEdit={setEditing}
				onDelete={handleDelete}
			/>

			{workspace && (
				<WorkspaceMembers key={`members-${workspace.id}`} workspace={workspace} />
			)}
			{workspace && (
				<WorkspaceInvitations key={`invitations-${workspace.id}`} workspace={workspace} />
			)}
		</div>
	);
}
