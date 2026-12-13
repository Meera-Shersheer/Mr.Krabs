export type WorkspaceType = "Personal" | "Organization";
export type WorkspaceRole = "Owner" | "Member";

export interface AdminWorkspaceOwner {
  userId: string;
  name: string;
}

export interface AdminWorkspace {
  id: number;
  name: string;
  type: WorkspaceType;
  createdAt: string;
  memberCount: number;
  activeSharedGoals: number;
  owner: AdminWorkspaceOwner | null;
}

export interface AdminWorkspaceMember {
  userId: string;
  name: string;
  role: WorkspaceRole;
  joinedAt: string;
  participationPercentage: number;
}

export interface AdminWorkspaceDetails {
  workspace: AdminWorkspace;
  members: AdminWorkspaceMember[];
}

export interface WorkspaceOwnershipSettings {
  enabled: boolean;
  inactivityDays: number;
  rowVersion: string;
}

export interface UpdateWorkspaceOwnershipSettings {
  enabled: boolean;
  inactivityDays: number;
  rowVersion: string;
}

export interface TransferWorkspaceOwnership {
  newOwnerUserId: string;
}