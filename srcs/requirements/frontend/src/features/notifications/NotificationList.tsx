import { formatDateTime } from "../../lib/format";
import { cn } from "../../lib/cn";
import { Badge, Button } from "../../components/ui/Primitives";
import type { Notification } from "./types";

function parseBroadcast(message: string) {
	const [header, ...contentLines] = message.split(/\r?\n/);
	const match = /^\[(Info|Warning|Maintenance)\]\s+(.+)$/.exec(header ?? "");

	if (!match) return null;

	const lastLine = contentLines.at(-1)?.trim();
	let actionUrl: string | null = null;
	if (lastLine) {
		try {
			const url = new URL(lastLine);
			if (url.protocol === "http:" || url.protocol === "https:") {
				actionUrl = url.toString();
				contentLines.pop();
			}
		} catch {
			// The final line is announcement text, not an action URL.
		}
	}

	return {
		type: match[1] as "Info" | "Warning" | "Maintenance",
		title: match[2],
		message: contentLines.join("\n").trim(),
		actionUrl,
	};
}

interface NotificationListProps {
	notifications: Notification[];
	/** Hide the per-item actions, for the compact bell dropdown. */
	compact?: boolean;
	onToggleRead: (notification: Notification) => void;
	onDelete: (notification: Notification) => void;
}

export function NotificationList({
	notifications = [],
	compact = false,
	onToggleRead,
	onDelete,
}: NotificationListProps) {
	if (notifications.length === 0) {
		return <p className="py-4 text-sm text-ink-500">No notifications.</p>;
	}

	return (
		<ul className="divide-y divide-ink-100">
			{notifications.map((notification) => {
				const broadcast = parseBroadcast(notification.msg);

				return (
				<li
					key={notification.id}
					className={cn(
						"py-3 first:pt-2 last:pb-1",
						notification.isRead ? "opacity-60" : "opacity-100"
					)}
				>
					<div className="flex items-start gap-2">
						{!notification.isRead && (
							<span
								aria-label="Unread"
								className="mt-1.5 h-2 w-2 shrink-0 rounded-full bg-money-500"
							/>
						)}
						<div className="min-w-0 flex-1">
							{broadcast ? (
								<div className="space-y-1">
									<div className="flex flex-wrap items-center gap-2">
										<Badge
											tone={
												broadcast.type === "Warning"
													? "warning"
													: broadcast.type === "Maintenance"
														? "danger"
														: "info"
											}
										>
											{broadcast.type}
										</Badge>
										<strong className="break-words text-sm text-ink-900">
											{broadcast.title}
										</strong>
									</div>
									{broadcast.message && (
										<p className="whitespace-pre-line break-words text-sm text-ink-700">
											{broadcast.message}
										</p>
									)}
									{broadcast.actionUrl && (
										<a
											className="inline-block break-all text-sm font-semibold text-money-700 underline"
											href={broadcast.actionUrl}
											rel="noopener noreferrer"
											target="_blank"
										>
											Open announcement
										</a>
									)}
								</div>
							) : (
								<p
									className={cn(
										"whitespace-pre-line break-words text-sm",
										notification.isRead
											? "font-medium text-ink-600"
											: "font-semibold text-ink-900"
									)}
								>
									{notification.msg}
								</p>
							)}
							<small className="mt-1 block break-words text-xs text-ink-400">
								{formatDateTime(notification.createdAt)}
							</small>
							{!compact && (
								<div className="mt-2 flex flex-wrap gap-2">
									<Button
										variant="secondary"
										size="sm"
										onClick={() => onToggleRead(notification)}
									>
										{notification.isRead ? "Mark unread" : "Mark read"}
									</Button>
									<Button
										variant="danger"
										size="sm"
										onClick={() => onDelete(notification)}
									>
										Delete
									</Button>
								</div>
							)}
						</div>
					</div>
				</li>
				);
			})}
		</ul>
	);
}
