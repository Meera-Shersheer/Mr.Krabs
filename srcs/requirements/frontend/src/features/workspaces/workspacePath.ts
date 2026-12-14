import { matchPath } from "react-router-dom";

const WORKSPACE_PAGES = new Set([
	"dashboard",
	"transactions",
	"categories",
	"saving-goals",
	"budgets",
]);

export function buildWorkspacePath(
	workspaceId: number,
	pathname: string
): string | null {
	const match = matchPath(
		{ path: "/workspaces/:workspaceId/*", end: false },
		pathname
	);
	if (!match) return null;

	const subPath = (match.params["*"] ?? "").split("/").filter(Boolean)[0];
	if (!subPath) return `/workspaces/${workspaceId}`;

	const page = WORKSPACE_PAGES.has(subPath) ? subPath : "dashboard";
	return `/workspaces/${workspaceId}/${page}`;
}
