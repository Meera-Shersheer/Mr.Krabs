
import { http } from "../../../api/http";
import type {
  ComplianceDecision,
  ComplianceDecisionResult,
  ComplianceStatus,
  ComplianceRequestPage,
} from "./types";

const BASE = "/admin/compliance/export-requests";

export const adminComplianceService = {
  getRequests: (page = 1, status?: ComplianceStatus) => {
    const params = new URLSearchParams({ page: String(page) });

    if (status) {
      params.set("status", status);
    }

    return http<ComplianceRequestPage>(`${BASE}?${params.toString()}`);
  },

  decide: (id: string, decision: ComplianceDecision) =>
    http<ComplianceDecisionResult>(
      `${BASE}/${encodeURIComponent(id)}/${decision}`,
      { method: "POST" },
    ),
};
