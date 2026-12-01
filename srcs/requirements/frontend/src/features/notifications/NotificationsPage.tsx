import { useState } from "react";
import { NotificationList } from "./NotificationList";
import { useNotifications } from "./NotificationsContext";
import type { Notification } from "./types";

export function NotificationsPage() {
	const {
		notifications,
		unreadCount,
		isLoading,
		error,
		markRead,
		remove,
		markAllRead,
		removeAll,
	} = useNotifications();
	const [bulkAction, setBulkAction] = useState<"read" | "delete" | null>(null);

	const handleDelete = (notification: Notification) => {
		if (window.confirm("Delete this notification?")) {
			void remove(notification);
		}
	};

	const handleMarkAllRead = async () => {
		setBulkAction("read");
		await markAllRead();
		setBulkAction(null);
	};

	const handleDeleteAll = async () => {
		if (!window.confirm("Delete all notifications? This cannot be undone.")) return;
		setBulkAction("delete");
		await removeAll();
		setBulkAction(null);
	};

	return (
		<div>
			<h2>Notifications</h2>
			<p>{unreadCount === 0 ? "You're all caught up." : `${unreadCount} unread`}</p>

			{isLoading && <p>Loading...</p>}
			{error && <p style={{ color: "red" }}>Error: {error}</p>}
			<div style={{ display: "flex", gap: "0.5rem", marginBottom: "1rem" }}>
				<button
					type="button"
					disabled={isLoading || bulkAction !== null || unreadCount === 0}
					onClick={() => void handleMarkAllRead()}
				>
					{bulkAction === "read" ? "Marking as read..." : "Mark all as read"}
				</button>
				<button
					type="button"
					disabled={isLoading || bulkAction !== null || notifications.length === 0}
					onClick={() => void handleDeleteAll()}
				>
					{bulkAction === "delete" ? "Deleting..." : "Delete all"}
				</button>
			</div>

			<NotificationList
				notifications={notifications}
				onToggleRead={(notification) => void markRead(notification, !notification.isRead)}
				onDelete={handleDelete}
			/>
		</div>
	);
}
