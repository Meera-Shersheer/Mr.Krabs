import { useState } from "react";
import { useWorkspace } from "./WorkspaceContext";
import { useWorkspaces } from "./useWorkspaces";
import { WorkspaceForm } from "./WorkspaceForm";
import type { CreateWorkspaceDto } from "./types";

/**
 * Header control that switches the active workspace. It lives in the
 * workspaces feature (not in components/layout) so the layout stays
 * feature-agnostic.
 */
export function WorkspaceSwitcher() {
	const { workspace, workspaces, isLoading, selectWorkspace } = useWorkspace();
	const { create } = useWorkspaces();
	const [isCreating, setIsCreating] = useState(false);

	const handleCreate = async (dto: CreateWorkspaceDto) => {
		await create(dto);
		setIsCreating(false);
	};

	if (isLoading && workspaces.length === 0) {
		return (
			<aside>
				<p>Loading workspaces...</p>
			</aside>
		);
	}

	return (
		<aside>
			<div style={{ display: "inline-flex", gap: "0.5rem", alignItems: "center" }}>
				<label htmlFor="workspace-switcher">Workspace</label>
				<select
					id="workspace-switcher"
					value={workspace?.id ?? ""}
					onChange={(e) => {
						const next = workspaces.find((item) => item.id === Number(e.target.value));
						if (next) selectWorkspace(next);
					}}
				>
					{workspaces.length === 0 && <option value="">No workspaces</option>}
					{workspaces.map((item) => (
						<option key={item.id} value={item.id}>
							{item.name} ({item.type})
						</option>
					))}
				</select>
				<button type="button" onClick={() => setIsCreating(true)}>
					New workspace
				</button>
			</div>
			{isCreating && (
				<div role="dialog" aria-modal="true" aria-labelledby="new-workspace-title">
					<h2 id="new-workspace-title">New workspace</h2>
					<WorkspaceForm
						onSubmit={handleCreate}
						onCancel={() => setIsCreating(false)}
					/>
				</div>
			)}
		</aside>
	);
}
