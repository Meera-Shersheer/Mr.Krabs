import { useCallback, useEffect, useState } from "react";
import { workspaceMemberService } from "./workspaceMemberService";
import type { WorkspaceMember } from "./types";

/**
 * Members of one workspace. Mutations return `true` on success so the page can
 * react (for example, refresh the workspace list after leaving). Errors are
 * converted into `error` state instead of being thrown.
 */
export function useWorkspaceMembers(workspaceId: number | null) {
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
			setError(e instanceof Error ? e.message : "Could not load members");
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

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
			setError(e instanceof Error ? e.message : "Could not transfer ownership");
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
			setError(e instanceof Error ? e.message : "Could not remove member");
			return false;
		}
	};

	const leave = async (rowVersion: string): Promise<boolean> => {
		if (workspaceId == null) return false;
		setError(null);
		try {
			await workspaceMemberService.leave(workspaceId, rowVersion);
			return true;
		} catch (e) {
			setError(e instanceof Error ? e.message : "Could not leave workspace");
			return false;
		}
	};

	return { members, isLoading, error, refresh, transferOwnership, remove, leave };
}
