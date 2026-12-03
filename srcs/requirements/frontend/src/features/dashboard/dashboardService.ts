// features/dashboard/dashboardService.ts
import { http, httpDownload } from "../../api/http";
import type {
	DashboardFilters,
	DashboardReport,
	DashboardReportFormat,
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

	downloadReport: (
		workspaceId: number,
		filters: DashboardFilters,
		format: DashboardReportFormat
	) => {
		const params = reportParams(filters);
		params.set("format", format);
		return httpDownload(`${base(workspaceId)}/report?${params.toString()}`);
	},
};
