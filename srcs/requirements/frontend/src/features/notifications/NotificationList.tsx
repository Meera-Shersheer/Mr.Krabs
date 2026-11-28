import { formatDateTime } from "../../lib/format";
import type { Notification } from "./types";

interface NotificationListProps {
	notifications: Notification[];
	/** Hide the per-item actions, for the compact bell dropdown. */
	compact?: boolean;
	onToggleRead: (notification: Notification) => void;
	onDelete: (notification: Notification) => void;
}

export function NotificationList({
	notifications,
	compact = false,
	onToggleRead,
	onDelete,
}: NotificationListProps) {
	if (notifications.length === 0) {
		return <p>No notifications.</p>;
	}

	return (
		<ul style={{ listStyle: "none", padding: 0, margin: 0 }}>
			{notifications.map((notification) => (
				<li
					key={notification.id}
					style={{
						padding: "0.5rem 0",
						borderBottom: "1px solid #eee",
						opacity: notification.isRead ? 0.7 : 1,
					}}
				>
					<div style={{ fontWeight: notification.isRead ? "normal" : "bold" }}>
						{notification.actorUserFullName} {notification.msg}
					</div>
					<small>{formatDateTime(notification.createdAt)}</small>
					{!compact && (
						<div style={{ marginTop: "0.25rem" }}>
							<button type="button" onClick={() => onToggleRead(notification)}>
								{notification.isRead ? "Mark unread" : "Mark read"}
							</button>{" "}
							<button type="button" onClick={() => onDelete(notification)}>
								Delete
							</button>
						</div>
					)}
				</li>
			))}
		</ul>
	);
}
