// features/dashboard/dashboardService.ts
import { http, httpDownload } from "../../api/http";
import type {
	DashboardFilters,
	DashboardReport,
} from "./types";

const base = (workspaceId: number) => `/workspaces/${workspaceId}/dashboard`;

function reportParams(filters: DashboardFilters): URLSearchParams {
	const params = new URLSearchParams({
		startDate: filters.startDate,
		endDate: filters.endDate,
	});
	if (filters.categoryId != null) {
		params.set("categoryId", String(filters.categoryId));
	}
	return params;
}

export const dashboardService = {
	getReport: (workspaceId: number, filters: DashboardFilters) =>
		http<DashboardReport>(
			`${base(workspaceId)}/report?${reportParams(filters).toString()}`
		),

	downloadCsv: (workspaceId: number, filters: DashboardFilters) => {
		const params = reportParams(filters);
		params.set("format", "csv");
		return httpDownload(`${base(workspaceId)}/report?${params.toString()}`);
	},

	downloadPdf: (workspaceId: number, filters: DashboardFilters) => {
		const params = reportParams(filters);
		params.set("format", "pdf");
		const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;
		if (timeZone) params.set("timeZone", timeZone);
		return httpDownload(`${base(workspaceId)}/report?${params.toString()}`);
	},
};
