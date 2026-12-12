import { useState } from "react";
import { Pagination } from "../../components/ui/Pagination";
import {
	Alert,
	Badge,
	Button,
	Card,
	EmptyState,
	PageHeader,
} from "../../components/ui/Primitives";
import { SkeletonList } from "../../components/ui/Skeletons";
import { BRAND_ASSETS } from "../../lib/brand";
import { usePageClamp } from "../../lib/usePagination";
import { NotificationList } from "./NotificationList";
import { useNotifications } from "./useNotifications";
import type { Notification } from "./types";

export function NotificationsPage() {
	const {
		notifications,
		result,
		page,
		setPage,
		pageSize,
		changePageSize,
		unreadCount,
		isLoading,
		error,
		markRead,
		remove,
		markAllRead,
		removeAll,
	} = useNotifications();
	const [bulkAction, setBulkAction] = useState<"read" | "delete" | null>(null);
	usePageClamp(result, page, setPage);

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
		<div className="space-y-6">
			<PageHeader
				title={`Notifications${result ? ` (${result.total})` : ""}`}
				description={
					unreadCount === 0
						? "You're all caught up."
						: `${unreadCount} unread — stay on top of your money.`
				}
				actions={
					<>
						<Badge tone={unreadCount > 0 ? "warning" : "success"}>
							{unreadCount} unread
						</Badge>
						<Button
							type="button"
							variant="secondary"
							size="sm"
							disabled={isLoading || bulkAction !== null || unreadCount === 0}
							onClick={() => void handleMarkAllRead()}
						>
							{bulkAction === "read" ? "Marking as read..." : "Mark all as read"}
						</Button>
						<Button
							type="button"
							variant="danger"
							size="sm"
							disabled={
								isLoading || bulkAction !== null || !result || result.total === 0
							}
							onClick={() => void handleDeleteAll()}
						>
							{bulkAction === "delete" ? "Deleting..." : "Delete all"}
						</Button>
					</>
				}
			/>

			{error && <Alert tone="error">Error: {error}</Alert>}

			{isLoading ? (
				<SkeletonList rows={5} />
			) : result && result.total === 0 ? (
				<EmptyState
					title="No notifications yet"
					description="Activity from your workspaces will show up here."
					image={BRAND_ASSETS.coin}
				/>
			) : (
				<Card padding="sm">
					<NotificationList
						notifications={notifications}
						onToggleRead={(notification) =>
							void markRead(notification, !notification.isRead)
						}
						onDelete={handleDelete}
					/>
				</Card>
			)}

			{result && (
				<Pagination
					page={page}
					pageSize={pageSize}
					total={result.total}
					totalPages={result.totalPages}
					onPageChange={setPage}
					onPageSizeChange={changePageSize}
					disabled={isLoading}
				/>
			)}
		</div>
	);
}
