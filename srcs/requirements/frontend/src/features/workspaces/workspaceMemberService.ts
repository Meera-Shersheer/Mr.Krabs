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
	transferOwnership: (
		workspaceId: number,
		userId: string,
		currentOwnerRowVersion: string,
		newOwnerRowVersion: string
	) =>
		http<void>(`${base(workspaceId)}/${encodeURIComponent(userId)}/owner`, {
			method: "POST",
			body: JSON.stringify({ currentOwnerRowVersion, newOwnerRowVersion }),
		}),

	remove: (workspaceId: number, userId: string, rowVersion: string) => {
		const params = new URLSearchParams({ rowVersion });
		return http<void>(
			`${base(workspaceId)}/${encodeURIComponent(userId)}?${params.toString()}`,
			{ method: "DELETE" }
		);
	},

	// The current user leaves an organization workspace.
	leave: (workspaceId: number, rowVersion: string) => {
		const params = new URLSearchParams({ rowVersion });
		return http<void>(`${base(workspaceId)}/me?${params.toString()}`, {
			method: "DELETE",
		});
	},
};
