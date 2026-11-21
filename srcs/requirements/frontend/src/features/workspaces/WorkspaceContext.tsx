import { createContext, useCallback, useContext, useEffect, useState } from "react";
import type { ReactNode } from "react";
import { useAuth } from "../auth/AuthContext";
import { workspaceService } from "./workspaceService";
import type { Workspace } from "./types";

const WORKSPACE_KEY = "workspaceId";

interface WorkspaceContextValue {
	/** The workspace every feature page currently works against. */
	workspace: Workspace | null;
	workspaces: Workspace[];
	isLoading: boolean;
	error: string | null;
	selectWorkspace: (workspace: Workspace) => void;
	refresh: () => Promise<void>;
}

const WorkspaceContext = createContext<WorkspaceContextValue | null>(null);

function loadSavedWorkspaceId(): number | null {
	const saved = localStorage.getItem(WORKSPACE_KEY);
	if (!saved) return null;
	const id = Number(saved);
	return Number.isNaN(id) ? null : id;
}

/**
 * Global, cross-cutting state: loads the user's personal + organization
 * workspaces and remembers which one is active. Every feature page reads the
 * active workspace from here instead of managing its own selection.
 */
export function WorkspaceProvider({ children }: { children: ReactNode }) {
	const { user } = useAuth();
	const [workspaces, setWorkspaces] = useState<Workspace[]>([]);
	const [workspace, setWorkspace] = useState<Workspace | null>(null);
	const [isLoading, setIsLoading] = useState(true);
	const [error, setError] = useState<string | null>(null);

	const selectWorkspace = useCallback((next: Workspace) => {
		setWorkspace(next);
	}, []);

	const refresh = useCallback(async () => {
		setIsLoading(true);
		setError(null);
		try {
			const data = await workspaceService.getAll();
			const savedId = loadSavedWorkspaceId();
			setWorkspaces(data);
			setWorkspace((current) => {
				const preferredId = current?.id ?? savedId;
				return data.find((item) => item.id === preferredId) ?? data[0] ?? null;
			});
		} catch (e) {
			setError(e instanceof Error ? e.message : "Could not load workspaces");
		} finally {
			setIsLoading(false);
		}
	}, []);

	// Load on login, clear on logout.
	useEffect(() => {
		if (!user) {
			setWorkspaces([]);
			setWorkspace(null);
			setError(null);
			setIsLoading(false);
			return;
		}
		refresh();
	}, [user, refresh]);

	// Remember the selection between visits.
	useEffect(() => {
		if (workspace) {
			localStorage.setItem(WORKSPACE_KEY, String(workspace.id));
		} else {
			localStorage.removeItem(WORKSPACE_KEY);
		}
	}, [workspace]);

	return (
		<WorkspaceContext.Provider
			value={{ workspace, workspaces, isLoading, error, selectWorkspace, refresh }}
		>
			{children}
		</WorkspaceContext.Provider>
	);
}

export function useWorkspace() {
	const context = useContext(WorkspaceContext);
	if (!context) {
		throw new Error("useWorkspace must be used inside <WorkspaceProvider>");
	}
	return context;
}
