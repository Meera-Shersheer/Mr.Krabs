import { createContext, useCallback, useContext, useEffect, useRef, useState } from "react";
import type { ReactNode } from "react";
import { useAuth } from "../auth/useAuth";
import { usePaginationState } from "../../lib/usePagination";
import { NOTIFICATION_EVENTS } from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { notificationService } from "./notificationService";
import type { Notification, NotificationPage } from "./types";

const POLL_INTERVAL_MS = 45_000;

interface NotificationsContextValue {
	notifications: Notification[];
	bellNotifications: Notification[];
	result: NotificationPage | null;
	page: number;
	setPage: (page: number) => void;
	pageSize: number;
	changePageSize: (pageSize: number) => void;
	unreadCount: number;
	isLoading: boolean;
	error: string | null;
	refresh: () => Promise<void>;
	markRead: (notification: Notification, isRead: boolean) => Promise<void>;
	remove: (notification: Notification) => Promise<void>;
	markAllRead: () => Promise<void>;
	removeAll: () => Promise<void>;
}

const NotificationsContext = createContext<NotificationsContextValue | null>(null);

function toErrorMessage(error: unknown): string {
	return error instanceof Error ? error.message : "Something went wrong";
}

/**
 * Global notification state, shared by the header bell and the notifications
 * page so the unread badge never drifts from the list.
 *
 * Notifications belong to the authenticated user, not to a workspace, so this
 * provider does not depend on WorkspaceContext.
 */
export function NotificationsProvider({ children }: { children: ReactNode }) {
	const { user } = useAuth();
	const [notifications, setNotifications] = useState<Notification[]>([]);
	const [bellNotifications, setBellNotifications] = useState<Notification[]>([]);
	const [result, setResult] = useState<NotificationPage | null>(null);
	const [unreadCount, setUnreadCount] = useState(0);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);
	const { page, setPage, pageSize, changePageSize } = usePaginationState();

	// Used to drop responses that belong to a previous login session.
	const userRef = useRef(user);
	useEffect(() => {
		userRef.current = user;
	}, [user]);

	const refresh = useCallback(async () => {
		const requestedFor = userRef.current;
		if (!requestedFor) 
			return;
		await Promise.resolve();

    	if (userRef.current !== requestedFor) return;

		setIsLoading(true);
		setError(null);
		try {
			const [data, bellData] = await Promise.all([
				notificationService.getAll(page, pageSize),
				notificationService.getAll(1, 5),
			]);
			if (userRef.current === requestedFor) {
				const pageData = Array.isArray(data)
					? {
							page,
							pageSize,
							total: data.length,
							totalPages: Math.ceil(data.length / pageSize),
							unreadCount: data.filter((notification) => !notification.isRead).length,
							items: data,
						}
					: data;
				const bellItems = Array.isArray(bellData) ? bellData.slice(0, 5) : bellData.items;

				setNotifications(Array.isArray(pageData.items) ? pageData.items : []);
				setBellNotifications(Array.isArray(bellItems) ? bellItems : []);
				setResult(pageData);
				setUnreadCount(pageData.unreadCount);
			}
		} catch (e) {
			if (userRef.current === requestedFor) {
				setError(toErrorMessage(e));
			}
		} finally {
			if (userRef.current === requestedFor) {
    			setIsLoading(false);
			}
		}
	}, [page, pageSize]);

	// Live updates replace the need to wait for the next poll; the interval
	// stays as a fallback for missed events / a dropped connection.
	useRealtimeRefresh(NOTIFICATION_EVENTS, refresh);

	// Load on login (and poll while logged in); clear everything on logout.
		useEffect(() => {
		    if (!user) return;
		
		    const initialRefresh = window.setTimeout(() => {
		        void refresh();
		    }, 0);
		
		    const interval = window.setInterval(() => {
		        void refresh();
		    }, POLL_INTERVAL_MS);
		
		    return () => {
		        window.clearTimeout(initialRefresh);
		        window.clearInterval(interval);
		    };
		}, [user, refresh]);

	// A successful update rotates RowVersion, so always re-fetch instead of
	// mutating local state. A 409 (stale RowVersion) is resolved by the refresh.
	const markRead = useCallback(
		async (notification: Notification, isRead: boolean) => {
			setError(null);
			try {
				await notificationService.setRead(notification.id, {
					isRead,
					rowVersion: notification.rowVersion,
				});
			} catch (e) {
				setError(toErrorMessage(e));
			} finally {
				await refresh();
			}
		},
		[refresh]
	);

	const remove = useCallback(
		async (notification: Notification) => {
			setError(null);
			try {
				await notificationService.remove(notification.id, notification.rowVersion);
			} catch (e) {
				setError(toErrorMessage(e));
			} finally {
				await refresh();
			}
		},
		[refresh]
	);

	const markAllRead = useCallback(async () => {
		setError(null);
		try {
			await notificationService.markAllRead();
		} catch (e) {
			setError(toErrorMessage(e));
		} finally {
			await refresh();
		}
	}, [refresh]);

	const removeAll = useCallback(async () => {
		setError(null);
		try {
			await notificationService.removeAll();
		} catch (e) {
			setError(toErrorMessage(e));
		} finally {
			await refresh();
		}
	}, [refresh]);

	const visibleNotifications = user ? notifications : [];
	const visibleBellNotifications = user ? bellNotifications : [];
	const visibleResult = user ? result : null;
	const visibleUnreadCount = user ? unreadCount : 0;
	const visibleIsLoading = user ? isLoading : false;
	const visibleError = user ? error : null;


	return (
		<NotificationsContext.Provider
		value={{
		    notifications: visibleNotifications,
		    bellNotifications: visibleBellNotifications,
		    result: visibleResult,
		    page,
		    setPage,
		    pageSize,
		    changePageSize,
		    unreadCount: visibleUnreadCount,
		    isLoading: visibleIsLoading,
		    error: visibleError,
		    refresh,
		    markRead,
		    remove,
		    markAllRead,
		    removeAll,
		}}
		>
			{children}
		</NotificationsContext.Provider>
	);
}

export function useNotifications() {
	const context = useContext(NotificationsContext);
	if (!context) {
		throw new Error("useNotifications must be used inside <NotificationsProvider>");
	}
	return context;
}
