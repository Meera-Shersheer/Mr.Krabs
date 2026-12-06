import {
	createContext,
	useCallback,
	useContext,
	useEffect,
	useRef,
	useState,
} from "react";
import type { ReactNode } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import { getFriendlyErrorMessage } from "../../api/http";
import {
	clearLastWorkspaceId as clearStoredLastWorkspaceId,
	getLastWorkspaceStorageKey,
	parseStoredWorkspaceId,
	readLastWorkspaceId,
	writeLastWorkspaceId,
} from "../../lib/lastWorkspace";
import { useAuth } from "../auth/AuthContext";
import { WORKSPACE_LIST_EVENTS } from "../realtime/hubEvents";
import { useHubGroup } from "../realtime/useHubGroup";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { workspaceService } from "./workspaceService";
import type { Workspace } from "./types";

interface WorkspaceContextValue {
	/** The workspace every feature page currently works against. */
	workspace: Workspace | null;
	personalWorkspace: Workspace | null;
	lastWorkspaceId: number | null;
	activeWorkspaceId: number | null;
	workspaces: Workspace[];
	isLoading: boolean;
	error: string | null;
	selectWorkspace: (workspace: Workspace) => void;
	addWorkspace: (workspace: Workspace) => void;
	clearLastWorkspace: (workspaceId?: number) => void;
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
	const [storedLastWorkspace, setStoredLastWorkspace] = useState(() => ({
		userId: user?.id ?? null,
		id: user ? readLastWorkspaceId(user.id) : null,
	}));
	const previousUserId = useRef(user?.id ?? null);

	const selectWorkspace = useCallback((next: Workspace) => {
		navigate(`/workspaces/${next.id}/dashboard`);
	}, [navigate]);
	const addWorkspace = useCallback((next: Workspace) => {
		setWorkspaces((current) => [
			...current.filter((workspace) => workspace.id !== next.id),
			next,
		]);
	}, []);

	const setLastWorkspace = useCallback((workspaceId: number | null) => {
		if (!user) return;
		setStoredLastWorkspace({ userId: user.id, id: workspaceId });
		if (workspaceId == null) {
			clearStoredLastWorkspaceId(user.id);
		} else {
			writeLastWorkspaceId(user.id, workspaceId);
		}
	}, [user]);

	const clearLastWorkspace = useCallback((workspaceId?: number) => {
		if (!user) return;
		if (
			storedLastWorkspace.userId !== user.id ||
			(workspaceId != null && storedLastWorkspace.id !== workspaceId)
		) {
			return;
		}
		clearStoredLastWorkspaceId(user.id);
		setStoredLastWorkspace({ userId: user.id, id: null });
	}, [storedLastWorkspace, user]);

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
		const previousId = previousUserId.current;
		const currentId = user?.id ?? null;
		if (previousId !== currentId) {
			if (previousId) clearStoredLastWorkspaceId(previousId);
			previousUserId.current = currentId;
			setStoredLastWorkspace({
				userId: currentId,
				id: user ? readLastWorkspaceId(user.id) : null,
			});
		}

		if (!user) {
			setWorkspaces([]);
			setError(null);
			setIsLoading(false);
			return;
		}
		refresh();
	}, [user, refresh]);

	const workspacePath = location.pathname.match(/^\/workspaces\/([^/]+)/);
	const hasWorkspacePath = workspacePath !== null;
	const routeIdText = workspacePath?.[1];
	const parsedRouteWorkspaceId =
		routeIdText && /^[1-9]\d*$/.test(routeIdText) ? Number(routeIdText) : null;
	const routeWorkspaceId =
		parsedRouteWorkspaceId != null &&
		Number.isSafeInteger(parsedRouteWorkspaceId) &&
		parsedRouteWorkspaceId > 0
			? parsedRouteWorkspaceId
			: null;
	const personalWorkspace =
		workspaces.find((item) => item.type === "Personal") ?? null;
	const userLastWorkspaceId =
		storedLastWorkspace.userId === (user?.id ?? null)
			? storedLastWorkspace.id
			: null;
	const validLastWorkspaceId =
		userLastWorkspaceId != null &&
		workspaces.some((item) => item.id === userLastWorkspaceId)
			? userLastWorkspaceId
			: null;
	const activeWorkspaceId =
		routeWorkspaceId ?? validLastWorkspaceId ?? personalWorkspace?.id ?? null;
	const workspace = hasWorkspacePath
		? workspaces.find((item) => item.id === routeWorkspaceId) ?? null
		: workspaces.find((item) => item.id === activeWorkspaceId) ??
			personalWorkspace;

	// Realtime: keep this connection in the active workspace group and refetch
	// the workspace list whenever membership or a workspace itself changes.
	useHubGroup(workspace?.id ?? null, refresh);
	useRealtimeRefresh(WORKSPACE_LIST_EVENTS, refresh);

	useEffect(() => {
		if (
			!isLoading &&
			!error &&
			userLastWorkspaceId != null &&
			!workspaces.some((item) => item.id === userLastWorkspaceId)
		) {
			setLastWorkspace(null);
		}
	}, [error, isLoading, setLastWorkspace, userLastWorkspaceId, workspaces]);

	useEffect(() => {
		const workspaceExistsInUrl =
			hasWorkspacePath &&
			routeWorkspaceId != null &&
			!isLoading &&
			!error &&
			workspaces.some((item) => item.id === routeWorkspaceId);
		if (workspaceExistsInUrl && userLastWorkspaceId !== routeWorkspaceId) {
			setLastWorkspace(routeWorkspaceId);
		}
	}, [
		error,
		hasWorkspacePath,
		isLoading,
		routeWorkspaceId,
		setLastWorkspace,
		userLastWorkspaceId,
		workspaces,
	]);

	useEffect(() => {
		if (!user) return;
		const key = getLastWorkspaceStorageKey(user.id);
		const handleStorage = (event: StorageEvent) => {
			if (event.key !== key || routeWorkspaceId != null) return;
			setStoredLastWorkspace({
				userId: user.id,
				id: parseStoredWorkspaceId(event.newValue),
			});
		};
		window.addEventListener("storage", handleStorage);
		return () => window.removeEventListener("storage", handleStorage);
	}, [routeWorkspaceId, user]);

	return (
		<WorkspaceContext.Provider
			value={{
				workspace,
				personalWorkspace,
				lastWorkspaceId: validLastWorkspaceId,
				activeWorkspaceId,
				workspaces,
				isLoading,
				error,
				selectWorkspace,
				addWorkspace,
				clearLastWorkspace,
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
