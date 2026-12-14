import { useState } from "react";
import { Link } from "react-router-dom";
import { Skeleton } from "../../components/ui/Skeletons";
import { Alert } from "../../components/ui/Primitives";
import { NotificationList } from "./NotificationList";
import { useNotifications } from "./useNotifications";

/** Header bell: unread badge plus the newest notifications in a dropdown. */
export function NotificationBell() {
	const { bellNotifications, unreadCount, isLoading, error, refresh, markRead, remove } =
		useNotifications();
	const [open, setOpen] = useState(false);

	const toggle = () => {
		const next = !open;
		setOpen(next);
		if (next) void refresh();
	};

	const badge = unreadCount > 99 ? "99+" : String(unreadCount);

	return (
		<div className="fixed bottom-4 right-4 z-40 sm:bottom-6 sm:right-6">
			<button
				type="button"
				aria-label={`Notifications (${unreadCount} unread)`}
				aria-expanded={open}
				onClick={toggle}
				className="relative grid h-12 w-12 place-items-center rounded-full border border-ink-200 bg-white text-xl text-ink-700 shadow-float transition hover:bg-sand-50"
			>
				🔔
				{unreadCount > 0 && (
					<span className="absolute -right-1 -top-1 min-w-5 rounded-full bg-danger-600 px-1 text-center text-[0.65rem] font-bold leading-5 text-white ring-2 ring-white">
						{badge}
					</span>
				)}
			</button>

			{open && (
				<div className="fixed inset-x-4 bottom-20 z-50 max-h-[min(70dvh,34rem)] overflow-y-auto overscroll-contain rounded-card border border-ink-100 bg-white p-4 shadow-float sm:absolute sm:inset-x-auto sm:bottom-14 sm:right-0 sm:w-[22rem]">
					<div className="flex items-center justify-between gap-3 border-b border-ink-100 pb-2">
						<strong className="font-display text-sm text-ink-900">Notifications</strong>
						{unreadCount > 0 && (
							<span className="rounded-full bg-danger-50 px-2 py-0.5 text-[0.65rem] font-bold text-danger-700">
								{unreadCount} new
							</span>
						)}
					</div>

					{isLoading && (
						<div className="space-y-3 py-3" role="status" aria-label="Loading notifications">
							<Skeleton className="h-3 w-3/4" />
							<Skeleton className="h-3 w-1/2" />
							<Skeleton className="h-3 w-2/3" />
							<span className="sr-only">Loading notifications…</span>
						</div>
					)}
					{error && (
						<Alert tone="error" className="mt-3 text-xs">
							{error}
						</Alert>
					)}

					<NotificationList
						notifications={bellNotifications}
						compact
						onToggleRead={(notification) => markRead(notification, !notification.isRead)}
						onDelete={remove}
					/>

					<p className="mt-3 border-t border-ink-100 pt-2 text-sm">
						<Link to="/notifications" onClick={() => setOpen(false)}>
							View all notifications
						</Link>
					</p>
				</div>
			)}
		</div>
	);
}
