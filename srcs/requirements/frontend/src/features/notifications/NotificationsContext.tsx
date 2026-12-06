import { createContext, useCallback, useContext, useEffect, useRef, useState } from "react";
import type { ReactNode } from "react";
import { useAuth } from "../auth/AuthContext";
import { NOTIFICATION_EVENTS } from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { notificationService } from "./notificationService";
import type { Notification } from "./types";

const POLL_INTERVAL_MS = 45_000;

interface NotificationsContextValue {
	notifications: Notification[];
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
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	// Used to drop responses that belong to a previous login session.
	const userRef = useRef(user);
	useEffect(() => {
		userRef.current = user;
	}, [user]);

	const refresh = useCallback(async () => {
		const requestedFor = userRef.current;
		if (!requestedFor) {
			setNotifications([]);
			setIsLoading(false);
			return;
		}

		setIsLoading(true);
		setError(null);
		try {
			const data = await notificationService.getAll();
			if (userRef.current === requestedFor) {
				setNotifications(data);
			}
		} catch (e) {
			if (userRef.current === requestedFor) {
				setError(toErrorMessage(e));
			}
		} finally {
			setIsLoading(false);
		}
	}, []);

	// Live updates replace the need to wait for the next poll; the interval
	// stays as a fallback for missed events / a dropped connection.
	useRealtimeRefresh(NOTIFICATION_EVENTS, refresh);

	// Load on login (and poll while logged in); clear everything on logout.
	useEffect(() => {
		if (!user) {
			setNotifications([]);
			setError(null);
			setIsLoading(false);
			return;
		}

		refresh();
		const timer = setInterval(refresh, POLL_INTERVAL_MS);
		return () => clearInterval(timer);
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
		const unread = notifications.filter((notification) => !notification.isRead);
		const results = await Promise.allSettled(
			unread.map((notification) =>
				notificationService.setRead(notification.id, {
					isRead: true,
					rowVersion: notification.rowVersion,
				})
			)
		);
		const failures = results
			.filter((result): result is PromiseRejectedResult => result.status === "rejected")
			.map((result) => toErrorMessage(result.reason));
		await refresh();
		if (failures.length > 0) {
			setError((current) =>
				[current, `Could not mark ${failures.length} notification(s) as read: ${failures[0]}`]
					.filter(Boolean)
					.join(" ")
			);
		}
	}, [notifications, refresh]);

	const removeAll = useCallback(async () => {
		setError(null);
		const results = await Promise.allSettled(
			notifications.map((notification) =>
				notificationService.remove(notification.id, notification.rowVersion)
			)
		);
		const failures = results
			.filter((result): result is PromiseRejectedResult => result.status === "rejected")
			.map((result) => toErrorMessage(result.reason));
		await refresh();
		if (failures.length > 0) {
			setError((current) =>
				[current, `Could not delete ${failures.length} notification(s): ${failures[0]}`]
					.filter(Boolean)
					.join(" ")
			);
		}
	}, [notifications, refresh]);

	const unreadCount = notifications.filter((notification) => !notification.isRead).length;

	return (
		<NotificationsContext.Provider
			value={{
				notifications,
				unreadCount,
				isLoading,
				error,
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
