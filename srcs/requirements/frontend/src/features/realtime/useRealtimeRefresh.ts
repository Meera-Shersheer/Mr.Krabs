import { useEffect, useRef } from "react";
import { useHub } from "./HubContext";
import type { HubEvent } from "./hubEvents";

interface RealtimeRefreshOptions {
	/** Skip subscribing, for example while no workspace is selected. */
	enabled?: boolean;
	/** Coalesces a burst (and the paired XxxEvent + NotificationsUpdated). */
	delayMs?: number;
}

/**
 * Re-fetches a resource when any of `events` arrives. The backend sends
 * payload-less signals, so REST stays the source of truth.
 *
 * `refresh` is kept in a ref: it can be an inline or filter-dependent callback
 * without causing a resubscribe on every render.
 */
export function useRealtimeRefresh(
	events: readonly HubEvent[],
	refresh: () => void | Promise<void>,
	{ enabled = true, delayMs = 250 }: RealtimeRefreshOptions = {}
) {
	const { connection } = useHub();
	const refreshRef = useRef(refresh);
	const timerRef = useRef<number | null>(null);

	useEffect(() => {
		refreshRef.current = refresh;
	});

	const eventKey = events.join("|");

	useEffect(() => {
		if (!enabled) return;

		const listener = () => {
			if (timerRef.current !== null) window.clearTimeout(timerRef.current);
			timerRef.current = window.setTimeout(() => {
				timerRef.current = null;
				void refreshRef.current();
			}, delayMs);
		};

		const names = eventKey.split("|") as HubEvent[];
		for (const name of names) connection.on(name, listener);

		return () => {
			for (const name of names) connection.off(name, listener);
			if (timerRef.current !== null) {
				window.clearTimeout(timerRef.current);
				timerRef.current = null;
			}
		};
	}, [connection, delayMs, enabled, eventKey]);
}
