import { useCallback, useEffect, useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { DASHBOARD_EVENTS } from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { dashboardService } from "./dashboardService";
import type { DashboardFilters, DashboardReport } from "./types";

/** Aggregated report for the active workspace dashboard. */
export function useDashboard(
	workspaceId: number | null,
	filters: DashboardFilters
) {
	const { startDate, endDate, categoryId } = filters;
	const [report, setReport] = useState<DashboardReport | null>(null);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const refresh = useCallback(async () => {
		if (workspaceId == null) {
			setReport(null);
			setIsLoading(false);
			setError(null);
			return;
		}
		setIsLoading(true);
		setError(null);
		try {
			setReport(
				await dashboardService.getReport(workspaceId, {
					startDate,
					endDate,
					categoryId,
				})
			);
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId, startDate, endDate, categoryId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	useRealtimeRefresh(DASHBOARD_EVENTS, refresh, {
		enabled: workspaceId != null,
	});

	return { report, isLoading, error, refresh };
}
