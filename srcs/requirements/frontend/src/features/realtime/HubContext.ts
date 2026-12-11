
import { createContext } from "react";
import type { HubConnection } from "@microsoft/signalr";

export type HubStatus =
    | "connecting"
    | "connected"
    | "reconnecting"
    | "disconnected";

export interface HubContextValue {
    /** The single shared connection. Handlers survive reconnects. */
    connection: HubConnection;
    status: HubStatus;
    /** Bumped after a successful reconnect: group membership must be restored. */
    generation: number;
}

export const HubContext = createContext<HubContextValue | null>(null);
