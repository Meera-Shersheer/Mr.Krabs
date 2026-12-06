import {
	HubConnectionBuilder,
	HubConnectionState,
	LogLevel,
} from "@microsoft/signalr";
import type { HubConnection } from "@microsoft/signalr";
import {
	createContext,
	useContext,
	useEffect,
	useRef,
	useState,
} from "react";
import type { ReactNode } from "react";
import { useAuth } from "../auth/AuthContext";
import { tokenStorage } from "../auth/tokenStorage";

export type HubStatus =
	| "connecting"
	| "connected"
	| "reconnecting"
	| "disconnected";

interface HubContextValue {
	/** The single shared connection. Handlers survive reconnects. */
	connection: HubConnection;
	status: HubStatus;
	/** Bumped after a successful reconnect: group membership must be restored. */
	generation: number;
}

const HubContext = createContext<HubContextValue | null>(null);

// In Docker the hub is same-origin behind nginx; in dev it points at the API.
const HUB_URL = import.meta.env.VITE_HUB_URL ?? "/hubs/financial-tracker";

function createConnection(): HubConnection {
	return new HubConnectionBuilder()
		.withUrl(HUB_URL, {
			// Called for every HTTP request, so a re-login is picked up on reconnect.
			accessTokenFactory: () => tokenStorage.get() ?? "",
		})
		.withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
		.configureLogging(LogLevel.Warning)
		.build();
}

// One connection per tab. SignalR connections are stateful and expensive, and
// a module-level instance keeps React StrictMode's mount/unmount/mount cycle
// from opening two sockets.
let sharedConnection: HubConnection | null = null;

function getConnection(): HubConnection {
	sharedConnection ??= createConnection();
	return sharedConnection;
}

// start/stop are async and must not overlap ("cannot start during start").
let lifecycle: Promise<void> = Promise.resolve();

function enqueue(task: () => Promise<void>): Promise<void> {
	lifecycle = lifecycle.then(task, task).catch(() => {
		// Keep the queue usable even if a start/stop call fails.
	});
	return lifecycle;
}

function toStatus(state: HubConnectionState): HubStatus {
	switch (state) {
		case HubConnectionState.Connected:
			return "connected";
		case HubConnectionState.Connecting:
			return "connecting";
		case HubConnectionState.Reconnecting:
			return "reconnecting";
		default:
			return "disconnected";
	}
}

export function HubProvider({ children }: { children: ReactNode }) {
	const { user } = useAuth();
	const connection = getConnection();
	const [status, setStatus] = useState<HubStatus>(() =>
		toStatus(connection.state)
	);
	const [generation, setGeneration] = useState(0);
	const stopTimer = useRef<number | null>(null);

	useEffect(() => {
		if (!user) return;
		let cancelled = false;

		connection.onreconnecting(() => {
			if (!cancelled) setStatus("reconnecting");
		});
		connection.onreconnected(() => {
			if (!cancelled) {
				setStatus("connected");
				setGeneration((current) => current + 1);
			}
		});
		connection.onclose(() => {
			if (!cancelled) setStatus("disconnected");
		});

		// Cancel a stop that StrictMode scheduled during its throwaway unmount.
		if (stopTimer.current !== null) {
			window.clearTimeout(stopTimer.current);
			stopTimer.current = null;
		}

		void enqueue(async () => {
			// Already started (or a queued start will handle it).
			if (connection.state !== HubConnectionState.Disconnected) {
				if (!cancelled) setStatus(toStatus(connection.state));
				return;
			}
			if (!cancelled) setStatus("connecting");
			try {
				await connection.start();
				if (!cancelled) setStatus("connected");
			} catch (error) {
				if (!cancelled) setStatus("disconnected");
				console.error("SignalR connection failed", error);
			}
		});

		return () => {
			cancelled = true;
			// Defer the stop one tick so StrictMode's immediate remount keeps the
			// socket. A real logout/unmount still stops it.
			stopTimer.current = window.setTimeout(() => {
				stopTimer.current = null;
				void enqueue(() => connection.stop());
			}, 0);
		};
	}, [connection, user]);

	return (
		<HubContext.Provider value={{ connection, status, generation }}>
			{children}
		</HubContext.Provider>
	);
}

export function useHub(): HubContextValue {
	const context = useContext(HubContext);
	if (!context) {
		throw new Error("useHub must be used inside <HubProvider>");
	}
	return context;
}
