export type WorkspaceType = "Personal" | "Organization";
export type WorkspaceRole = "Owner" | "Member";
export type InvitationStatus = "Pending" | "Accepted" | "Declined";

export interface Workspace {
	id: number;
	name: string;
	type: WorkspaceType;
	isOwner: boolean;
	createdAt: string;
	rowVersion: string;
}

export interface CreateWorkspaceDto {
	name: string;
}

export interface UpdateWorkspaceDto {
	name: string;
	rowVersion: string;
}

export interface WorkspaceMember {
	id: number;
	workspaceId: number;
	userId: string;
	name: string;
	email: string;
	role: WorkspaceRole;
	joinedAt: string;
	rowVersion: string;
}

export interface WorkspaceInvitation {
	id: number;
	workspaceId: number;
	workspaceName: string;
	inviterUserId: string;
	inviterName: string;
	inviteeEmail: string;
	status: InvitationStatus;
	createdAt: string;
	rowVersion: string;
}

export interface CreateWorkspaceInvitationDto {
	inviteeEmail: string;
}
