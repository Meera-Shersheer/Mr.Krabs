import { useEffect, useRef, useState } from "react";
import { Link } from "react-router-dom";
import { NotificationList } from "./NotificationList";
import { useNotifications } from "./NotificationsContext";

const MAX_VISIBLE = 5;

const badgeStyle: React.CSSProperties = {
	position: "absolute",
	top: "-0.4rem",
	right: "-0.4rem",
	minWidth: "1.1rem",
	padding: "0 0.25rem",
	borderRadius: "999px",
	background: "#d33",
	color: "white",
	fontSize: "0.7rem",
	lineHeight: "1.1rem",
	textAlign: "center",
};

const dropdownStyle: React.CSSProperties = {
	position: "fixed",
	right: "1rem",
	bottom: "4rem",
	zIndex: 1000,
	width: "min(22rem, calc(100vw - 2rem))",
	maxHeight: "min(24rem, calc(100vh - 5rem))",
	overflowY: "auto",
	padding: "0.5rem",
	boxSizing: "border-box",
	background: "white",
	border: "1px solid #ddd",
	borderRadius: 4,
	boxShadow: "0 4px 12px rgba(0, 0, 0, 0.12)",
};

/** Header bell: unread badge plus the newest notifications in a dropdown. */
export function NotificationBell() {
	const { notifications, unreadCount, isLoading, error, refresh, markRead, remove } =
		useNotifications();
	const [open, setOpen] = useState(false);
	const containerRef = useRef<HTMLDivElement>(null);

	const toggle = () => {
		const next = !open;
		setOpen(next);
		if (next) void refresh();
	};

	// Close when clicking outside the bell/dropdown.
	useEffect(() => {
		if (!open) return;
		const handlePointerDown = (event: MouseEvent) => {
			if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
				setOpen(false);
			}
		};
		document.addEventListener("mousedown", handlePointerDown);
		return () => document.removeEventListener("mousedown", handlePointerDown);
	}, [open]);

	const badge = unreadCount > 99 ? "99+" : String(unreadCount);

	return (
		<div
			ref={containerRef}
			style={{
				position: "fixed",
				right: "1rem",
				bottom: "1rem",
				zIndex: 1000,
			}}
		>
			<button
				type="button"
				aria-label={`Notifications (${unreadCount} unread)`}
				aria-expanded={open}
				onClick={toggle}
				style={{ position: "relative" }}
			>
				🔔
				{unreadCount > 0 && <span style={badgeStyle}>{badge}</span>}
			</button>

			{open && (
				<div style={dropdownStyle}>
					<strong>Notifications</strong>
					{isLoading && <p>Loading...</p>}
					{error && <p style={{ color: "red" }}>Error: {error}</p>}
					<NotificationList
						notifications={notifications.slice(0, MAX_VISIBLE)}
						compact
						onToggleRead={(notification) => markRead(notification, !notification.isRead)}
						onDelete={remove}
					/>
					<p style={{ margin: "0.5rem 0 0" }}>
						<Link to="/notifications" onClick={() => setOpen(false)}>
							View all notifications
						</Link>
					</p>
				</div>
			)}
		</div>
	);
}
