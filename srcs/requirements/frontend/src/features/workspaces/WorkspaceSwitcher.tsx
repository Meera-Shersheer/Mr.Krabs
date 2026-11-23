import { useNavigate } from "react-router-dom";
import { useWorkspace } from "./WorkspaceContext";

/**
 * Header control that switches the active workspace. It lives in the
 * workspaces feature (not in components/layout) so the layout stays
 * feature-agnostic.
 */
export function WorkspaceSwitcher() {
	const { workspace, workspaces, isLoading, selectWorkspace } = useWorkspace();
	const navigate = useNavigate();

	if (isLoading && workspaces.length === 0) {
		return <span>Loading workspaces...</span>;
	}

	return (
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
			<button type="button" onClick={() => navigate("/workspaces")}>
				Manage
			</button>
		</div>
	);
}
