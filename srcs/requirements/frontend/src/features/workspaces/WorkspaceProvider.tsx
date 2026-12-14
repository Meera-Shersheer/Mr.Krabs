
import {
	useCallback,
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
import { useAuth } from "../auth/useAuth";
import { WORKSPACE_LIST_EVENTS } from "../realtime/hubEvents";
import { useHubGroup } from "../realtime/useHubGroup";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { workspaceService } from "./workspaceService";
import type { Workspace } from "./types";
import { WorkspaceContext } from "./WorkspaceContext";
import { buildWorkspacePath } from "./workspacePath";


const EMPTY_WORKSPACES: Workspace[] = [];
export function WorkspaceProvider({ children }: { children: ReactNode }) {
	const { user } = useAuth();
	const isAdmin = user?.roles.includes("Admin") ?? false;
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

	const addWorkspace = useCallback((next: Workspace) => {
		setWorkspaces((current) => [
			...current.filter((workspace) => workspace.id !== next.id),
			next,
		]);
	}, []);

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
	    if (!user || isAdmin) return;
	
	    await Promise.resolve();
	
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
	}, [user, isAdmin]);

	// Load on login. Logout is handled through derived values below.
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
	
	    if (!user || isAdmin) {
    		return;
		}
	
	    const initialRefresh = window.setTimeout(() => {
	        void refresh();
	    }, 0);
	
	    return () => window.clearTimeout(initialRefresh);
	}, [user, isAdmin, refresh]);

	const workspacePath = location.pathname.match(/^\/workspaces\/([^/]+)/);
	const hasWorkspacePath = workspacePath !== null;
	const routeIdText = workspacePath?.[1];

	const parsedRouteWorkspaceId =
		routeIdText && /^[1-9]\d*$/.test(routeIdText)
			? Number(routeIdText)
			: null;

	const routeWorkspaceId =
		parsedRouteWorkspaceId != null &&
		Number.isSafeInteger(parsedRouteWorkspaceId) &&
		parsedRouteWorkspaceId > 0
			? parsedRouteWorkspaceId
			: null;
	
	// Never expose workspace data to a logged-out user.
	const visibleWorkspaces = user && !isAdmin ? workspaces : EMPTY_WORKSPACES;
	const visibleIsLoading = user && !isAdmin ? isLoading : false;
	const visibleError = user && !isAdmin ? error : null;

	const personalWorkspace =
		visibleWorkspaces.find((item) => item.type === "Personal") ?? null;

	const userLastWorkspaceId =
		storedLastWorkspace.userId === (user?.id ?? null)
			? storedLastWorkspace.id
			: null;

	const validLastWorkspaceId =
		userLastWorkspaceId != null &&
		visibleWorkspaces.some((item) => item.id === userLastWorkspaceId)
			? userLastWorkspaceId
			: null;

	const routeWorkspaceIsValid =
		hasWorkspacePath &&
		routeWorkspaceId != null &&
		!visibleIsLoading &&
		!visibleError &&
		visibleWorkspaces.some((item) => item.id === routeWorkspaceId);

	const activeWorkspaceId =
		routeWorkspaceId ?? validLastWorkspaceId ?? personalWorkspace?.id ?? null;

	const workspace = hasWorkspacePath
		? visibleWorkspaces.find((item) => item.id === routeWorkspaceId) ?? null
		: visibleWorkspaces.find((item) => item.id === activeWorkspaceId) ??
			personalWorkspace;

	// The URL takes precedence as the saved workspace when it is valid.
	const lastWorkspaceId = routeWorkspaceIsValid
		? routeWorkspaceId
		: validLastWorkspaceId;

	const selectWorkspace = useCallback((
		next: Workspace,
		{ keepCurrentPage = true }: { keepCurrentPage?: boolean } = {}
	) => {
		if (next.id === activeWorkspaceId) return;

		if (!keepCurrentPage) {
			navigate(`/workspaces/${next.id}/dashboard`);
			return;
		}

		const path = buildWorkspacePath(next.id, location.pathname);
		if (path) {
			navigate(path);
			return;
		}

		if (!user) return;
		writeLastWorkspaceId(user.id, next.id);
		setStoredLastWorkspace({ userId: user.id, id: next.id });
	}, [activeWorkspaceId, location.pathname, navigate, user]);

	useHubGroup(workspace?.id ?? null, refresh);
	useRealtimeRefresh(WORKSPACE_LIST_EVENTS, refresh, {
    enabled: !isAdmin,
});

	// Remove an invalid saved workspace from persistent storage.
	// The effective value is already derived as null above.
	useEffect(() => {
		if (
			!user ||
			visibleIsLoading ||
			visibleError ||
			userLastWorkspaceId == null ||
			visibleWorkspaces.some((item) => item.id === userLastWorkspaceId)
		) {
			return;
		}

		clearStoredLastWorkspaceId(user.id);
	}, [
		user,
		userLastWorkspaceId,
		visibleIsLoading,
		visibleError,
		visibleWorkspaces,
	]);

	// Persist a valid workspace route without causing a React state update.
	useEffect(() => {
		if (
			user &&
			routeWorkspaceIsValid &&
			userLastWorkspaceId !== routeWorkspaceId
		) {
			writeLastWorkspaceId(user.id, routeWorkspaceId);
		}
	}, [user, routeWorkspaceIsValid, routeWorkspaceId, userLastWorkspaceId]);

	// Synchronize saved workspace selection across browser tabs.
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
				lastWorkspaceId,
				activeWorkspaceId,
				workspaces: visibleWorkspaces,
				isLoading: visibleIsLoading,
				error: visibleError,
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

