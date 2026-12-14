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
	const [isLoading, setIsLoading] = useState(true);
	const [error, setError] = useState<string | null>(null);

	const fetchReceived = useCallback(async () => {
		if (!includeReceived) return null;

		return workspaceInvitationService.getReceived(
			receivedPage,
			receivedPageSize
		);
	}, [includeReceived, receivedPage, receivedPageSize]);

	const fetchSent = useCallback(async () => {
		if (workspaceId == null || !canManageSent) return null;

		return workspaceInvitationService.getSent(
			workspaceId,
			sentPage,
			sentPageSize
		);
	}, [workspaceId, canManageSent, sentPage, sentPageSize]);

	const refreshReceived = useCallback(async () => {
		try {
			const result = await fetchReceived();

			if (result) {
				setReceived(result.items);
				setReceivedResult(result);
			}
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		}
	}, [fetchReceived]);

	const refreshSent = useCallback(async () => {
		try {
			const result = await fetchSent();

			if (result) {
				setSent(result.items);
				setSentResult(result);
			} else {
				setSent([]);
				setSentResult(null);
			}
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		}
	}, [fetchSent]);

	const refresh = useCallback(async () => {
		setIsLoading(true);
		setError(null);

		try {
			const [receivedData, sentData] = await Promise.all([
				fetchReceived(),
				fetchSent(),
			]);

			if (receivedData) {
				setReceived(receivedData.items);
				setReceivedResult(receivedData);
			}

			if (sentData) {
				setSent(sentData.items);
				setSentResult(sentData);
			} else {
				setSent([]);
				setSentResult(null);
			}
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		} finally {
			setIsLoading(false);
		}
	}, [fetchReceived, fetchSent]);


	useEffect(() => {
	    let active = true;

	    Promise.all([fetchReceived(), fetchSent()])
	        .then(([receivedData, sentData]) => {
	            if (!active) return;

	            if (receivedData) {
	                setReceived(receivedData.items);
	                setReceivedResult(receivedData);
	            }

	            if (sentData) {
	                setSent(sentData.items);
	                setSentResult(sentData);
	            } else {
	                setSent([]);
	                setSentResult(null);
	            }
	        })
	        .catch((e: unknown) => {
	            if (active) {
	                setError(getFriendlyErrorMessage(e));
	            }
	        })
	        .finally(() => {
	            if (active) {
	                setIsLoading(false);
	            }
	        });

	    return () => {
	        active = false;
	    };
	}, [fetchReceived, fetchSent]);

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
