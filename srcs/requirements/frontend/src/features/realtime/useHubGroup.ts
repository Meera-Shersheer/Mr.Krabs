import { useEffect, useRef } from "react";
import { useHub } from "./useHub";
import { HubConnectionState } from "@microsoft/signalr";

/**
 * Joins the SignalR group of the active workspace (and leaves the previous
 * one). Group membership is per connection id, so reconnects must rejoin;
 * `generation`/`status` from the hub context drive that.
 *
 * `onJoined` runs after every successful join — including reconnects — to
 * cover events missed between connecting and joining.
 */
export function useHubGroup(workspaceId: number | null, onJoined?: () => void) {
	const { connection, status, generation } = useHub();
	const onJoinedRef = useRef(onJoined);

	useEffect(() => {
		onJoinedRef.current = onJoined;
	});

	useEffect(() => {
		if (status !== "connected" || connection.state !== HubConnectionState.Connected || workspaceId == null) return;

		let active = true;
		void connection
			.invoke("JoinWorkspaceGroup", workspaceId)
			.then(() => {
				if (active) onJoinedRef.current?.();
			})
			.catch((error: unknown) => {


				if (connection.state !== HubConnectionState.Connected) {
                return;
            }
				// Most likely "You are not a member of this workspace."; the REST
				// layer (and polling) keeps the app correct either way.
				console.warn(
					`Could not join realtime updates for workspace ${workspaceId}`,
					error
				);
			});

		return () => {
			active = false;


			if (connection.state === HubConnectionState.Connected) {
			void connection
				.invoke("LeaveWorkspaceGroup", workspaceId)
				.catch(() => {
					// The connection may already be closing; nothing to do.
				}); }
		};
	}, [connection, generation, status, workspaceId]);
}
