import { useWorkspace } from "./WorkspaceContext";
import { workspaceService } from "./workspaceService";
import type { CreateWorkspaceDto, UpdateWorkspaceDto } from "./types";

/**
 * Workspace CRUD actions. The workspace list lives in `WorkspaceContext`.
 */
export function useWorkspaces() {
	const { addWorkspace, refresh, selectWorkspace } = useWorkspace();

	const create = async (dto: CreateWorkspaceDto) => {
		const created = await workspaceService.create(dto);
		addWorkspace(created);
		selectWorkspace(created);
	};

	const update = async (id: number, dto: UpdateWorkspaceDto) => {
		await workspaceService.update(id, dto);
		await refresh();
	};

	const remove = async (id: number, rowVersion: string) => {
		await workspaceService.remove(id, rowVersion);
		await refresh();
	};

	return { create, update, remove };
}
