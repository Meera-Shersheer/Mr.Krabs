import { useWorkspace } from "./WorkspaceContext";
import { workspaceService } from "./workspaceService";
import type { CreateWorkspaceDto, UpdateWorkspaceDto } from "./types";

/**
 * Workspace CRUD actions. The list itself lives in `WorkspaceContext`, so this
 * hook only wraps the service and refreshes/corrects the global selection.
 */
export function useWorkspaces() {
	const { refresh, selectWorkspace } = useWorkspace();

	const create = async (dto: CreateWorkspaceDto) => {
		const created = await workspaceService.create(dto);
		await refresh();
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
