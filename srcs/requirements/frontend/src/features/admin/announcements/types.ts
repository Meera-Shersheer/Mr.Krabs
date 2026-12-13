export type BroadcastAudience =
  | "ALL"
  | "SELECTED"
  | "WORKSPACEOWNERS"
  | "INACTIVE";

export type BroadcastType =
  | "Info"
  | "Warning"
  | "Maintenance";

export interface AdminBroadcastRequest {
  audience: BroadcastAudience;
  userIds: string[];
  title: string;
  message: string;
  type: BroadcastType;
  sendEmail: boolean;
  actionUrl: string | null;
}

export interface AdminBroadcastResult {
  recipientCount: number;
  emailsSent: number;
  emailsFailed: number;
  emailsSkipped: number;
}