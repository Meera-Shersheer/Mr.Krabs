
import { useCallback, useEffect, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
import { WORKSPACE_MEMBER_EVENTS } from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { useWorkspace } from "./WorkspaceContext";
import { workspaceMemberService } from "./workspaceMemberService";
import type { WorkspaceMember } from "./types";

type MembersLoadState = {
	workspaceId: number;
	members: WorkspaceMember[];
	isLoading: boolean;
	error: string | null;
};

/**
 * Members of one workspace. Mutations return `true` on success so the page can
 * react (for example, refresh the workspace list after leaving). Errors are
 * converted into `error` state instead of being thrown.
 */
export function useWorkspaceMembers(workspaceId: number | null) {
	const { clearLastWorkspace, lastWorkspaceId } = useWorkspace();
	const [loadState, setLoadState] = useState<MembersLoadState | null>(null);

	const fetchMembers = useCallback(async () => {
		if (workspaceId == null) return [];
		return workspaceMemberService.getAll(workspaceId);
	}, [workspaceId]);

	const refresh = useCallback(async () => {
		if (workspaceId == null) {
			setLoadState(null);
			return;
		}

		setLoadState((previous) => ({
			workspaceId,
			members:
				previous?.workspaceId === workspaceId
					? previous.members
					: [],
			isLoading: true,
			error: null,
		}));

		try {
			const members = await fetchMembers();

			setLoadState({
				workspaceId,
				members,
				isLoading: false,
				error: null,
			});
		} catch (e) {
			setLoadState((previous) => ({
				workspaceId,
				members:
					previous?.workspaceId === workspaceId
						? previous.members
						: [],
				isLoading: false,
				error: getFriendlyErrorMessage(e),
			}));
		}
	}, [workspaceId, fetchMembers]);

	useEffect(() => {
		if (workspaceId == null) return;

		let cancelled = false;

		fetchMembers()
			.then((members) => {
				if (cancelled) return;

				setLoadState({
					workspaceId,
					members,
					isLoading: false,
					error: null,
				});
			})
			.catch((e: unknown) => {
				if (cancelled) return;

				setLoadState((previous) => ({
					workspaceId,
					members:
						previous?.workspaceId === workspaceId
							? previous.members
							: [],
					isLoading: false,
					error: getFriendlyErrorMessage(e),
				}));
			});

		return () => {
			cancelled = true;
		};
	}, [workspaceId, fetchMembers]);

	const currentState =
		loadState?.workspaceId === workspaceId ? loadState : null;

	const members = currentState?.members ?? [];
	const isLoading =
		workspaceId != null && (currentState?.isLoading ?? true);
	const error = currentState?.error ?? null;

	useRealtimeRefresh(WORKSPACE_MEMBER_EVENTS, refresh, {
		enabled: workspaceId != null,
	});

	const transferOwnership = async (
		userId: string,
		currentOwnerRowVersion: string,
		newOwnerRowVersion: string
	): Promise<boolean> => {
		if (workspaceId == null) return false;

		setLoadState((previous) => ({
			workspaceId,
			members:
				previous?.workspaceId === workspaceId
					? previous.members
					: [],
			isLoading: previous?.workspaceId === workspaceId
				? previous.isLoading
				: false,
			error: null,
		}));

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

			setLoadState((previous) => ({
				workspaceId,
				members:
					previous?.workspaceId === workspaceId
						? previous.members
						: [],
				isLoading: previous?.workspaceId === workspaceId
					? previous.isLoading
					: false,
				error: getFriendlyErrorMessage(e),
			}));
			return false;
		}
	};

	const remove = async (
		userId: string,
		rowVersion: string
	): Promise<boolean> => {
		if (workspaceId == null) return false;

		setLoadState((previous) => ({
			workspaceId,
			members:
				previous?.workspaceId === workspaceId
					? previous.members
					: [],
			isLoading: previous?.workspaceId === workspaceId
				? previous.isLoading
				: false,
			error: null,
		}));

		try {
			await workspaceMemberService.remove(workspaceId, userId, rowVersion);
			await refresh();
			return true;
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();

			setLoadState((previous) => ({
				workspaceId,
				members:
					previous?.workspaceId === workspaceId
						? previous.members
						: [],
				isLoading: previous?.workspaceId === workspaceId
					? previous.isLoading
					: false,
				error: getFriendlyErrorMessage(e),
			}));
			return false;
		}
	};

	const leave = async (rowVersion: string): Promise<boolean> => {
		if (workspaceId == null) return false;

		setLoadState((previous) => ({
			workspaceId,
			members:
				previous?.workspaceId === workspaceId
					? previous.members
					: [],
			isLoading: previous?.workspaceId === workspaceId
				? previous.isLoading
				: false,
			error: null,
		}));

		try {
			await workspaceMemberService.leave(workspaceId, rowVersion);
			if (lastWorkspaceId === workspaceId) {
				clearLastWorkspace(workspaceId);
			}
			return true;
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();

			setLoadState((previous) => ({
				workspaceId,
				members:
					previous?.workspaceId === workspaceId
						? previous.members
						: [],
				isLoading: previous?.workspaceId === workspaceId
					? previous.isLoading
					: false,
				error: getFriendlyErrorMessage(e),
			}));
			return false;
		}
	};

	return {
		members,
		isLoading,
		error,
		refresh,
		transferOwnership,
		remove,
		leave,
	};
}
