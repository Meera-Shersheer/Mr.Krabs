
import { useContext } from "react";
import {
    HubContext,
    type HubContextValue,
} from "./HubContext";

export function useHub(): HubContextValue {
    const context = useContext(HubContext);

    if (!context) {
        throw new Error("useHub must be used inside <HubProvider>");
    }

    return context;
}
