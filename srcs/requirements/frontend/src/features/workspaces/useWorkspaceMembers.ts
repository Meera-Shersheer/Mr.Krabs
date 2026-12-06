import { useCallback, useEffect, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
import { WORKSPACE_MEMBER_EVENTS } from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { useWorkspace } from "./WorkspaceContext";
import { workspaceMemberService } from "./workspaceMemberService";
import type { WorkspaceMember } from "./types";

/**
 * Members of one workspace. Mutations return `true` on success so the page can
 * react (for example, refresh the workspace list after leaving). Errors are
 * converted into `error` state instead of being thrown.
 */
export function useWorkspaceMembers(workspaceId: number | null) {
	const { clearLastWorkspace, lastWorkspaceId } = useWorkspace();
	const [members, setMembers] = useState<WorkspaceMember[]>([]);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const refresh = useCallback(async () => {
		if (workspaceId == null) {
			setMembers([]);
			return;
		}
		setIsLoading(true);
		setError(null);
		try {
			setMembers(await workspaceMemberService.getAll(workspaceId));
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	useRealtimeRefresh(WORKSPACE_MEMBER_EVENTS, refresh, {
		enabled: workspaceId != null,
	});

	const transferOwnership = async (
		userId: string,
		currentOwnerRowVersion: string,
		newOwnerRowVersion: string
	): Promise<boolean> => {
		if (workspaceId == null) return false;
		setError(null);
		try {
			await workspaceMemberService.transferOwnership(
				workspaceId,
				userId,
				currentOwnerRowVersion,
				newOwnerRowVersion
			);
			await refresh();
			return true;
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			setError(getFriendlyErrorMessage(e));
			return false;
		}
	};

	const remove = async (userId: string, rowVersion: string): Promise<boolean> => {
		if (workspaceId == null) return false;
		setError(null);
		try {
			await workspaceMemberService.remove(workspaceId, userId, rowVersion);
			await refresh();
			return true;
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			setError(getFriendlyErrorMessage(e));
			return false;
		}
	};

	const leave = async (rowVersion: string): Promise<boolean> => {
		if (workspaceId == null) return false;
		setError(null);
		try {
			await workspaceMemberService.leave(workspaceId, rowVersion);
			if (lastWorkspaceId === workspaceId) clearLastWorkspace(workspaceId);
			return true;
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			setError(getFriendlyErrorMessage(e));
			return false;
		}
	};

	return { members, isLoading, error, refresh, transferOwnership, remove, leave };
}
