// features/workspaces/workspaceMemberService.ts
import { http } from "../../api/http";
import type { WorkspaceMember } from "./types";

const base = (workspaceId: number) => `/workspaces/${workspaceId}/members`;

export const workspaceMemberService = {
	getAll: (workspaceId: number) =>
		http<WorkspaceMember[]>(base(workspaceId)),

	getById: (workspaceId: number, userId: string) =>
		http<WorkspaceMember>(`${base(workspaceId)}/${encodeURIComponent(userId)}`),

	// Transfers ownership from the current owner to another member.
	transferOwnership: (workspaceId: number, userId: string) =>
		http<void>(`${base(workspaceId)}/${encodeURIComponent(userId)}/owner`, {
			method: "POST",
		}),

	remove: (workspaceId: number, userId: string) =>
		http<void>(`${base(workspaceId)}/${encodeURIComponent(userId)}`, {
			method: "DELETE",
		}),

	// The current user leaves an organization workspace.
	leave: (workspaceId: number) =>
		http<void>(`${base(workspaceId)}/me`, { method: "DELETE" }),
};
