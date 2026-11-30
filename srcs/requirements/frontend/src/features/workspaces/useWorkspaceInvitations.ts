import { useCallback, useEffect, useState } from "react";
import { workspaceInvitationService } from "./workspaceInvitationService";
import type { WorkspaceInvitation } from "./types";

/**
 * Invitations have two sides:
 * - received: every user can see invitations addressed to their email;
 * - sent: only the owner of an organization workspace may list/send/cancel.
 *
 * Pass `canManageSent = false` for personal workspaces or non-owners so the
 * sent request (which would return 403) is never fired.
 */
export function useWorkspaceInvitations(
	workspaceId: number | null,
	canManageSent: boolean
) {
	const [received, setReceived] = useState<WorkspaceInvitation[]>([]);
	const [sent, setSent] = useState<WorkspaceInvitation[]>([]);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const refreshReceived = useCallback(async () => {
		try {
			setReceived(await workspaceInvitationService.getReceived());
		} catch (e) {
			setError(e instanceof Error ? e.message : "Could not load invitations");
		}
	}, []);

	const refreshSent = useCallback(async () => {
		if (workspaceId == null || !canManageSent) {
			setSent([]);
			return;
		}
		try {
			setSent(await workspaceInvitationService.getSent(workspaceId));
		} catch (e) {
			setError(e instanceof Error ? e.message : "Could not load sent invitations");
		}
	}, [workspaceId, canManageSent]);

	const refresh = useCallback(async () => {
		setIsLoading(true);
		setError(null);
		await Promise.all([refreshReceived(), refreshSent()]);
		setIsLoading(false);
	}, [refreshReceived, refreshSent]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	const invite = async (email: string): Promise<boolean> => {
		if (workspaceId == null) return false;
		setError(null);
		try {
			await workspaceInvitationService.create(workspaceId, {
				inviteeEmail: email,
			});
			await refreshSent();
			return true;
		} catch (e) {
			setError(e instanceof Error ? e.message : "Could not send invitation");
			return false;
		}
	};

	const accept = async (id: number, rowVersion: string): Promise<boolean> => {
		setError(null);
		try {
			await workspaceInvitationService.accept(id, rowVersion);
			await refreshReceived();
			return true;
		} catch (e) {
			setError(e instanceof Error ? e.message : "Could not accept invitation");
			return false;
		}
	};

	const decline = async (id: number, rowVersion: string): Promise<boolean> => {
		setError(null);
		try {
			await workspaceInvitationService.decline(id, rowVersion);
			await refreshReceived();
			return true;
		} catch (e) {
			setError(e instanceof Error ? e.message : "Could not decline invitation");
			return false;
		}
	};

	const cancel = async (id: number, rowVersion: string): Promise<boolean> => {
		if (workspaceId == null) return false;
		setError(null);
		try {
			await workspaceInvitationService.cancel(workspaceId, id, rowVersion);
			await refreshSent();
			return true;
		} catch (e) {
			setError(e instanceof Error ? e.message : "Could not cancel invitation");
			return false;
		}
	};

	return {
		received,
		sent,
		isLoading,
		error,
		refresh,
		invite,
		accept,
		decline,
		cancel,
	};
}
