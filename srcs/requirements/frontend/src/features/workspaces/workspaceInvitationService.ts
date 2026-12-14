// features/workspaces/workspaceInvitationService.ts
import { http } from "../../api/http";
import type { PaginatedResult } from "../../api/pagination";
import { toQueryString } from "../../api/query";
import type {
	WorkspaceInvitation,
	WorkspaceMember,
	CreateWorkspaceInvitationDto,
} from "./types";

const BASE = "/workspace-invitations";
const sentBase = (workspaceId: number) => `/workspaces/${workspaceId}/invitations`;

export const workspaceInvitationService = {
	// Invitee side
	getReceived: (page = 1, pageSize = 25) =>
		http<PaginatedResult<WorkspaceInvitation>>(
			`${BASE}/received?${toQueryString({ page, pageSize })}`
		),
	accept: (id: number, rowVersion: string) =>
		http<WorkspaceMember>(`${BASE}/${id}/accept`, {
			method: "POST",
			body: JSON.stringify({ rowVersion }),
		}),
	decline: (id: number, rowVersion: string) =>
		http<void>(`${BASE}/${id}/decline`, {
			method: "POST",
			body: JSON.stringify({ rowVersion }),
		}),

	// Owner side
		getSent: (workspaceId: number, page = 1, pageSize = 25) =>
			http<PaginatedResult<WorkspaceInvitation>>(
				`${sentBase(workspaceId)}?${toQueryString({ page, pageSize })}`
			),
	getSentById: (workspaceId: number, id: number) =>
		http<WorkspaceInvitation>(`${sentBase(workspaceId)}/${id}`),
	create: (workspaceId: number, dto: CreateWorkspaceInvitationDto) =>
		http<WorkspaceInvitation>(sentBase(workspaceId), {
			method: "POST",
			body: JSON.stringify(dto),
		}),
	cancel: (workspaceId: number, id: number, rowVersion: string) => {
		const params = new URLSearchParams();
		params.set("rowVersion", rowVersion);
		return http<void>(`${sentBase(workspaceId)}/${id}?${params.toString()}`, {
			method: "DELETE",
		});
	},
};
