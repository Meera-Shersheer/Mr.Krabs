import { useAuth } from "../auth/AuthContext";
import { useHub } from "./HubContext";
import type { HubStatus } from "./HubContext";

const LABELS: Record<HubStatus, string> = {
	connected: "Live",
	connecting: "Connecting…",
	reconnecting: "Reconnecting…",
	disconnected: "Offline",
};

const COLORS: Record<HubStatus, string> = {
	connected: "#2e7d32",
	connecting: "#b26a00",
	reconnecting: "#b26a00",
	disconnected: "#b00020",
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
			style={{
				display: "inline-flex",
				alignItems: "center",
				gap: "0.35rem",
				marginRight: "0.75rem",
				fontSize: "0.85rem",
				color: "#555",
			}}
		>
			<span
				aria-hidden="true"
				style={{
					width: "0.5rem",
					height: "0.5rem",
					borderRadius: "50%",
					backgroundColor: COLORS[status],
				}}
			/>
			{LABELS[status]}
		</span>
	);
}
