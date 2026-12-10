import { useCallback, useEffect, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
import { DEFAULT_PAGE_SIZE } from "../../api/pagination";
import type { PaginatedResult } from "../../api/pagination";
import { INVITATION_EVENTS } from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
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
	canManageSent: boolean,
	includeReceived = false,
	receivedPage = 1,
	receivedPageSize = DEFAULT_PAGE_SIZE,
	sentPage = 1,
	sentPageSize = DEFAULT_PAGE_SIZE
) {
	const [received, setReceived] = useState<WorkspaceInvitation[]>([]);
	const [receivedResult, setReceivedResult] =
		useState<PaginatedResult<WorkspaceInvitation> | null>(null);
	const [sent, setSent] = useState<WorkspaceInvitation[]>([]);
	const [sentResult, setSentResult] =
		useState<PaginatedResult<WorkspaceInvitation> | null>(null);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const refreshReceived = useCallback(async () => {
		if (!includeReceived) {
			return;
		}
		try {
			const result = await workspaceInvitationService.getReceived(
				receivedPage,
				receivedPageSize
			);
			setReceived(result.items);
			setReceivedResult(result);
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		}
	}, [includeReceived, receivedPage, receivedPageSize]);

	const refreshSent = useCallback(async () => {
		if (workspaceId == null || !canManageSent) {
			setSent([]);
			setSentResult(null);
			return;
		}
		try {
			const result = await workspaceInvitationService.getSent(
				workspaceId,
				sentPage,
				sentPageSize
			);
			setSent(result.items);
			setSentResult(result);
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		}
	}, [workspaceId, canManageSent, sentPage, sentPageSize]);

	const refresh = useCallback(async () => {
		setIsLoading(true);
		setError(null);
		await Promise.all([refreshReceived(), refreshSent()]);
		setIsLoading(false);
	}, [refreshReceived, refreshSent]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	useRealtimeRefresh(INVITATION_EVENTS, refresh);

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
			if (e instanceof ApiError && e.status === 404) await refreshSent();
			setError(getFriendlyErrorMessage(e));
			return false;
		}
	};

	const accept = async (id: number, rowVersion: string): Promise<boolean> => {
		if (!includeReceived) return false;
		setError(null);
		try {
			await workspaceInvitationService.accept(id, rowVersion);
			await refreshReceived();
			return true;
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refreshReceived();
			setError(getFriendlyErrorMessage(e));
			return false;
		}
	};

	const decline = async (id: number, rowVersion: string): Promise<boolean> => {
		if (!includeReceived) return false;
		setError(null);
		try {
			await workspaceInvitationService.decline(id, rowVersion);
			await refreshReceived();
			return true;
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refreshReceived();
			setError(getFriendlyErrorMessage(e));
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
			if (e instanceof ApiError && e.status === 404) await refreshSent();
			setError(getFriendlyErrorMessage(e));
			return false;
		}
	};

	return {
		received,
		receivedResult,
		sent,
		sentResult,
		isLoading,
		error,
		refresh,
		invite,
		accept,
		decline,
		cancel,
	};
}
