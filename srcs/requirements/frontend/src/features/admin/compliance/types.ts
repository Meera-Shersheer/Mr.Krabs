
export type CompliancePurpose = "personal" | "financial" | "deletion";

export type ComplianceFormat = "json" | "csv" | "none";

export type ComplianceStatus =
  | "pending"
  | "approved"
  | "rejected"
  | "revoked";

export type ComplianceDecision = "approve" | "reject" | "revoke";

export interface ComplianceRequest {
  id: string;
  requesterId: string | null;
  purpose: CompliancePurpose;
  format: ComplianceFormat;
  status: ComplianceStatus;
  workspaceId: number | null;
  startDate: string | null;
  endDate: string | null;
  categoryId: number | null;
  submittedAt: string;
  decidedAt: string | null;
  expiresAt: string | null;
  downloadedAt: string | null;
}

export interface ComplianceDecisionResult {
  id: string;
  status: ComplianceStatus;
  expiresAt: string | null;
  confirmationEmail: "sent" | "unavailable";
}

export interface ComplianceRequestPage {
    items: ComplianceRequest[];
    hasNextPage: boolean;
}