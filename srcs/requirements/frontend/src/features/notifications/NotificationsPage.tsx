import { NotificationList } from "./NotificationList";
import { useNotifications } from "./NotificationsContext";
import type { Notification } from "./types";

export function NotificationsPage() {
	const { notifications, unreadCount, isLoading, error, markRead, remove } = useNotifications();

	const handleDelete = (notification: Notification) => {
		if (window.confirm("Delete this notification?")) {
			void remove(notification);
		}
	};

	return (
		<div>
			<h2>Notifications</h2>
			<p>{unreadCount === 0 ? "You're all caught up." : `${unreadCount} unread`}</p>

			{isLoading && <p>Loading...</p>}
			{error && <p style={{ color: "red" }}>Error: {error}</p>}

			<NotificationList
				notifications={notifications}
				onToggleRead={(notification) => void markRead(notification, !notification.isRead)}
				onDelete={handleDelete}
			/>
		</div>
	);
}
