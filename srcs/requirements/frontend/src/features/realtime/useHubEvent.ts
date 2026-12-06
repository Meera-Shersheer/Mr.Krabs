import { useEffect, useRef } from "react";
import { useHub } from "./HubContext";
import type { HubEvent } from "./hubEvents";

/**
 * Runs `handler` when the backend sends `event`. Handlers are kept in a ref so
 * inline callbacks do not unsubscribe/resubscribe on every render.
 */
export function useHubEvent(event: HubEvent, handler: () => void) {
	const { connection } = useHub();
	const handlerRef = useRef(handler);

	useEffect(() => {
		handlerRef.current = handler;
	});

	useEffect(() => {
		const listener = () => handlerRef.current();
		connection.on(event, listener);
		return () => {
			connection.off(event, listener);
		};
	}, [connection, event]);
}
