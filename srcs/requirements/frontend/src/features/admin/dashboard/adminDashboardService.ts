
import { http, httpDownload } from "../../../api/http";
import type {
  AdminDashboardSummary,
  AdminDashboardSpending,
} from "./types";

const BASE = "/admin/dashboard";

export const adminDashboardService = {
  getSummary: () =>
    http<AdminDashboardSummary>(BASE),

  getSpending: (othersThresholdPercent = 3) =>
    http<AdminDashboardSpending>(
      `${BASE}/spending?othersThresholdPercent=${othersThresholdPercent}`
    ),

  export: (format: "csv" | "pdf") => {
  const params = new URLSearchParams({ format });

  if (format === "pdf") {
    const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;

    if (timeZone) {
      params.set("timeZone", timeZone);
    }
  }

  return httpDownload(`${BASE}/export?${params.toString()}`);
},
};
