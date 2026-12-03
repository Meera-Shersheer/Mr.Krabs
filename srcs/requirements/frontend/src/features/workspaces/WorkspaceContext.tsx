import {
	createContext,
	useCallback,
	useContext,
	useEffect,
	useState,
} from "react";
import type { ReactNode } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import { getFriendlyErrorMessage } from "../../api/http";
import { useAuth } from "../auth/AuthContext";
import { workspaceService } from "./workspaceService";
import type { Workspace } from "./types";

interface WorkspaceContextValue {
	/** The workspace every feature page currently works against. */
	workspace: Workspace | null;
	personalWorkspace: Workspace | null;
	workspaces: Workspace[];
	isLoading: boolean;
	error: string | null;
	selectWorkspace: (workspace: Workspace) => void;
	addWorkspace: (workspace: Workspace) => void;
	refresh: () => Promise<void>;
}

const WorkspaceContext = createContext<WorkspaceContextValue | null>(null);

/**
 * Global, cross-cutting state: loads the user's personal + organization
 * workspaces. Workspace routes derive the active workspace from the URL.
 */
export function WorkspaceProvider({ children }: { children: ReactNode }) {
	const { user } = useAuth();
	const location = useLocation();
	const navigate = useNavigate();
	const [workspaces, setWorkspaces] = useState<Workspace[]>([]);
	const [isLoading, setIsLoading] = useState(true);
	const [error, setError] = useState<string | null>(null);

	const selectWorkspace = useCallback((next: Workspace) => {
		navigate(`/workspaces/${next.id}`);
	}, [navigate]);
	const addWorkspace = useCallback((next: Workspace) => {
		setWorkspaces((current) => [
			...current.filter((workspace) => workspace.id !== next.id),
			next,
		]);
	}, []);

	const refresh = useCallback(async () => {
		setIsLoading(true);
		setError(null);
		try {
			const data = await workspaceService.getAll();
			setWorkspaces(data);
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		} finally {
			setIsLoading(false);
		}
	}, []);

	// Load on login, clear on logout.
	useEffect(() => {
		if (!user) {
			setWorkspaces([]);
			setError(null);
			setIsLoading(false);
			return;
		}
		refresh();
	}, [user, refresh]);

	const workspacePath = location.pathname.match(/^\/workspaces\/([^/]+)/);
	const routeWorkspaceId = workspacePath ? Number(workspacePath[1]) : null;
	const personalWorkspace =
		workspaces.find((item) => item.type === "Personal") ?? null;
	const workspace = workspacePath
		? workspaces.find((item) => item.id === routeWorkspaceId) ?? null
		: personalWorkspace;

	return (
		<WorkspaceContext.Provider
			value={{
				workspace,
				personalWorkspace,
				workspaces,
				isLoading,
				error,
				selectWorkspace,
				addWorkspace,
				refresh,
			}}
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
