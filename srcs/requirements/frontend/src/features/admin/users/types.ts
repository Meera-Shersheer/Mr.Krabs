export interface AdminUser {
  userId: string;
  name: string;
  email: string | null;
  role: "Admin" | "User";
  accountStatus: "Active" | "Suspended" | "Banned";
  createdAt: string;
  lastActiveAt: string | null;
  workspaceCount: number;
  sharedGoalCount: number;
  emailConfirmed: boolean;
  twoFactorEnabled: boolean;
}

export interface AdminCreateUserRequest {
  fullName: string;
  email: string;
  role: "Admin" | "User";
}

export interface AdminCreateUserResponse {
  user: AdminUser;
  setupEmailSent: boolean;
}

export interface AdminUpdateUserRequest {
  fullName: string;
  email: string;
}

export interface AdminUpdateRoleRequest {
  role: "Admin" | "User";
}

export interface AdminUpdateStatusRequest {
  status: "Active" | "Suspended";
}

export interface AdminBanUserRequest {
  reason: string;
}

export interface AdminResetTwoFactorRequest {
  verificationNote: string;
}