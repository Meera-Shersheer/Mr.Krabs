// features/workspaces/workspaceInvitationService.ts
import { http } from "../../api/http";
import type {
	WorkspaceInvitation,
	WorkspaceMember,
	CreateWorkspaceInvitationDto,
} from "./types";

const BASE = "/workspace-invitations";
const sentBase = (workspaceId: number) => `/workspaces/${workspaceId}/invitations`;

export const workspaceInvitationService = {
	// Invitee side
	getReceived: () => http<WorkspaceInvitation[]>(`${BASE}/received`),
	accept: (id: number) =>
		http<WorkspaceMember>(`${BASE}/${id}/accept`, { method: "POST" }),
	decline: (id: number) =>
		http<void>(`${BASE}/${id}/decline`, { method: "POST" }),

	// Owner side
	getSent: (workspaceId: number) =>
		http<WorkspaceInvitation[]>(sentBase(workspaceId)),
	getSentById: (workspaceId: number, id: number) =>
		http<WorkspaceInvitation>(`${sentBase(workspaceId)}/${id}`),
	create: (workspaceId: number, dto: CreateWorkspaceInvitationDto) =>
		http<WorkspaceInvitation>(sentBase(workspaceId), {
			method: "POST",
			body: JSON.stringify(dto),
		}),
	cancel: (workspaceId: number, id: number) =>
		http<void>(`${sentBase(workspaceId)}/${id}`, { method: "DELETE" }),
};
