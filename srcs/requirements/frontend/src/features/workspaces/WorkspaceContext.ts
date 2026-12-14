import { createContext } from "react";
import type { Workspace } from "./types";

export interface WorkspaceContextValue {
    workspace: Workspace | null;
    personalWorkspace: Workspace | null;
    lastWorkspaceId: number | null;
    activeWorkspaceId: number | null;
    workspaces: Workspace[];
    isLoading: boolean;
    error: string | null;
    selectWorkspace: (
        workspace: Workspace,
        options?: { keepCurrentPage?: boolean },
    ) => void;
    addWorkspace: (workspace: Workspace) => void;
    clearLastWorkspace: (workspaceId?: number) => void;
    refresh: () => Promise<void>;
}

export const WorkspaceContext = createContext<WorkspaceContextValue | null>(null);