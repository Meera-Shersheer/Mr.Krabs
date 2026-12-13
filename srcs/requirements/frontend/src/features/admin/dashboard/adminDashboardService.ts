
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

  export: (format: "csv" | "pdf") =>
    httpDownload(`${BASE}/export?format=${format}`),
};
