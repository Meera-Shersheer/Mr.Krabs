import { useCallback, useEffect, useRef } from "react";
import { useHub } from "./useHub";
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
	const pausedRefreshCount = useRef(0);
	const pendingRefresh = useRef(false);
	const batchHadSuccess = useRef(false);

	useEffect(() => {
		refreshRef.current = refresh;
	});

	const scheduleRefresh = useCallback(() => {
		if (timerRef.current !== null) window.clearTimeout(timerRef.current);
		timerRef.current = window.setTimeout(() => {
			timerRef.current = null;
			if (pausedRefreshCount.current > 0) {
				pendingRefresh.current = true;
				return;
			}
			void refreshRef.current();
		}, delayMs);
	}, [delayMs]);

	const pauseRefresh = useCallback(() => {
		pausedRefreshCount.current += 1;
		if (timerRef.current !== null) {
			window.clearTimeout(timerRef.current);
			timerRef.current = null;
			pendingRefresh.current = true;
		}

		let resumed = false;
		return (succeeded: boolean) => {
			if (resumed) return;
			resumed = true;
			if (succeeded) batchHadSuccess.current = true;
			pausedRefreshCount.current -= 1;

			if (pausedRefreshCount.current === 0) {
				if (pendingRefresh.current && !batchHadSuccess.current) {
					scheduleRefresh();
				}
				pendingRefresh.current = false;
				batchHadSuccess.current = false;
			}
		};
	}, [scheduleRefresh]);

	const eventKey = events.join("|");

	useEffect(() => {
		if (!enabled) return;

		const listener = () => {
			if (pausedRefreshCount.current > 0) {
				pendingRefresh.current = true;
				return;
			}
			scheduleRefresh();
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
	}, [connection, enabled, eventKey, scheduleRefresh]);

	return pauseRefresh;
}
