import { useState } from "react";
import { formatDateTime } from "../../lib/format";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { useWorkspaceInvitations } from "../workspaces/useWorkspaceInvitations";
import { NotificationList } from "./NotificationList";
import { useNotifications } from "./NotificationsContext";
import type { Notification } from "./types";

export function NotificationsPage() {
	const { refresh: refreshWorkspaces } = useWorkspace();
	const {
		received: invitations,
		isLoading: invitationsLoading,
		error: invitationError,
		accept,
		decline,
	} = useWorkspaceInvitations(null, false);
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
	const [invitationActionId, setInvitationActionId] = useState<number | null>(null);
	const pendingInvitations = invitations.filter(
		(invitation) => invitation.status === "Pending"
	);

	const handleAcceptInvitation = async (id: number, rowVersion: string) => {
		setInvitationActionId(id);
		try {
			if (await accept(id, rowVersion)) await refreshWorkspaces();
		} finally {
			setInvitationActionId(null);
		}
	};

	const handleDeclineInvitation = async (id: number, rowVersion: string) => {
		setInvitationActionId(id);
		try {
			await decline(id, rowVersion);
		} finally {
			setInvitationActionId(null);
		}
	};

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

			<section>
				<h3>Workspace invitations</h3>
				{invitationsLoading && <p>Loading invitations...</p>}
				{invitationError && <p role="alert" style={{ color: "red" }}>{invitationError}</p>}
				{!invitationsLoading && pendingInvitations.length === 0 && (
					<p>No pending workspace invitations.</p>
				)}
				<ul>
					{pendingInvitations.map((invitation) => (
						<li key={invitation.id}>
							<strong>{invitation.workspaceName}</strong> — invited by{" "}
							{invitation.inviterName || "a member"} —{" "}
							{formatDateTime(invitation.createdAt)}{" "}
							<button
								type="button"
								disabled={invitationActionId !== null}
								onClick={() =>
									void handleAcceptInvitation(invitation.id, invitation.rowVersion)
								}
							>
								{invitationActionId === invitation.id ? "Processing..." : "Accept"}
							</button>{" "}
							<button
								type="button"
								disabled={invitationActionId !== null}
								onClick={() =>
									void handleDeclineInvitation(invitation.id, invitation.rowVersion)
								}
							>
								Reject
							</button>
						</li>
					))}
				</ul>
			</section>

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
