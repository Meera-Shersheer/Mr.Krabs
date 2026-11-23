import { formatDateTime } from "../../lib/format";
import type { Workspace } from "./types";

interface Props {
	workspaces: Workspace[];
	currentId: number | null;
	onSelect: (workspace: Workspace) => void;
	onEdit: (workspace: Workspace) => void;
	onDelete: (workspace: Workspace) => void;
}

export function WorkspaceList({
	workspaces,
	currentId,
	onSelect,
	onEdit,
	onDelete,
}: Props) {
	if (workspaces.length === 0) {
		return <p>No workspaces yet.</p>;
	}

	return (
		<ul>
			{workspaces.map((workspace) => {
				const canManage = workspace.type === "Organization" && workspace.isOwner;
				return (
					<li key={workspace.id}>
						<strong>{workspace.name}</strong> — {workspace.type}
						{workspace.isOwner && " — you are the owner"}
						{workspace.id === currentId && " — current"}
						{" — created "}
						{formatDateTime(workspace.createdAt)}
						{workspace.id !== currentId && (
							<button type="button" onClick={() => onSelect(workspace)}>
								Use
							</button>
						)}
						{canManage && (
							<>
								<button type="button" onClick={() => onEdit(workspace)}>
									Rename
								</button>
								<button type="button" onClick={() => onDelete(workspace)}>
									Delete
								</button>
							</>
						)}
					</li>
				);
			})}
		</ul>
	);
}
