import { useAuth } from "../auth/useAuth";
import { cn } from "../../lib/cn";
import { useHub } from "./useHub";
import type { HubStatus } from "./HubContext";

const LABELS: Record<HubStatus, string> = {
	connected: "Live",
	connecting: "Connecting…",
	reconnecting: "Reconnecting…",
	disconnected: "Offline",
};

const DOTS: Record<HubStatus, string> = {
	connected: "bg-money-500",
	connecting: "bg-warning-500",
	reconnecting: "bg-warning-500",
	disconnected: "bg-danger-500",
};

const TITLES: Record<HubStatus, string> = {
	connected: "Realtime updates are connected.",
	connecting: "Connecting to realtime updates…",
	reconnecting: "Connection lost. Trying to reconnect…",
	disconnected:
		"Realtime updates are offline. The app still refreshes periodically.",
};

/** Small header badge showing the SignalR connection state. */
export function RealtimeStatus() {
	const { user } = useAuth();
	const { status } = useHub();

	// The header is also rendered on the login/signup screens.
	if (!user) return null;

	return (
		<span
			role="status"
			aria-live="polite"
			title={TITLES[status]}
			data-status={status}
			className="inline-flex items-center gap-1.5 text-xs font-semibold text-ink-500"
		>
			<span
				aria-hidden="true"
				className={cn("h-2 w-2 rounded-full", DOTS[status])}
			/>
			<span className="hidden sm:inline">{LABELS[status]}</span>
		</span>
	);
}
