import { useWorkspace } from "./useWorkspace";
import { ApiError } from "../../api/http";
import { workspaceService } from "./workspaceService";
import type { CreateWorkspaceDto, UpdateWorkspaceDto } from "./types";



/**
 * Workspace CRUD actions. The workspace list lives in `WorkspaceContext`.
 */
export function useWorkspaces() {
	const {
		addWorkspace,
		clearLastWorkspace,
		lastWorkspaceId,
		refresh,
		selectWorkspace,
	} = useWorkspace();

	const create = async (dto: CreateWorkspaceDto) => {
		const created = await workspaceService.create(dto);
		addWorkspace(created);
		selectWorkspace(created, { keepCurrentPage: false });
	};

	const update = async (id: number, dto: UpdateWorkspaceDto) => {
		try {
			await workspaceService.update(id, dto);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	const remove = async (id: number, rowVersion: string) => {
		try {
			await workspaceService.remove(id, rowVersion);
			if (lastWorkspaceId === id) clearLastWorkspace(id);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	return { create, update, remove };
}


