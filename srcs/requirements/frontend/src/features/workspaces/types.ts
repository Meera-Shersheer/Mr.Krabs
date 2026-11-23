// features/workspaces/types.ts
// All shapes mirror the backend DTOs. Enums are serialized as strings because
// the backend registers JsonStringEnumConverter.

export type WorkspaceType = "Personal" | "Organization";
export type WorkspaceRole = "Owner" | "Member";
export type InvitationStatus = "Pending" | "Accepted" | "Declined";

// Backend: WorkspaceDto
export interface Workspace {
	id: number;
	name: string;
	type: WorkspaceType;
	isOwner: boolean;
	createdAt: string; // ISO timestamp
	rowVersion: string; // byte[] -> base64 string
}

// Backend: CreateWorkspaceDto
export interface CreateWorkspaceDto {
	name: string;
}

// Backend: UpdateWorkspaceDto
export interface UpdateWorkspaceDto {
	name: string;
	rowVersion: string;
}

// Backend: WorkspaceMemberDto
export interface WorkspaceMember {
	id: number;
	workspaceId: number;
	userId: string;
	name: string;
	email: string;
	role: WorkspaceRole;
	joinedAt: string; // ISO timestamp
}

// Backend: WorkspaceInvitationDto
export interface WorkspaceInvitation {
	id: number;
	workspaceId: number;
	workspaceName: string;
	inviterUserId: string;
	inviterName: string;
	inviteeEmail: string;
	status: InvitationStatus;
	createdAt: string; // ISO timestamp
}

// Backend: CreateWorkspaceInvitationDto
export interface CreateWorkspaceInvitationDto {
	inviteeEmail: string;
}
