
import { useCallback, useEffect, useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { DASHBOARD_EVENTS } from "../realtime/hubEvents";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";
import { dashboardService } from "./dashboardService";
import type { DashboardFilters, DashboardReport } from "./types";

type DashboardLoadState = {
	key: string;
	report: DashboardReport | null;
	isLoading: boolean;
	error: string | null;
};

/** Aggregated report for the active workspace dashboard. */
export function useDashboard(
	workspaceId: number | null,
	filters: DashboardFilters
) {
	const { startDate, endDate, categoryId } = filters;
	const [loadState, setLoadState] = useState<DashboardLoadState | null>(null);

	const requestKey = JSON.stringify([
		workspaceId,
		startDate,
		endDate,
		categoryId,
	]);

	const fetchReport = useCallback(async () => {
		if (workspaceId == null) return null;

		return dashboardService.getReport(workspaceId, {
			startDate,
			endDate,
			categoryId,
		});
	}, [workspaceId, startDate, endDate, categoryId]);

	const refresh = useCallback(async () => {
		if (workspaceId == null) {
			setLoadState({
				key: requestKey,
				report: null,
				isLoading: false,
				error: null,
			});
			return;
		}

		setLoadState((previous) => ({
			key: requestKey,
			report: previous?.key === requestKey ? previous.report : null,
			isLoading: true,
			error: null,
		}));

		try {
			const report = await fetchReport();

			setLoadState({
				key: requestKey,
				report,
				isLoading: false,
				error: null,
			});
		} catch (e) {
			setLoadState((previous) => ({
				key: requestKey,
				report: previous?.key === requestKey ? previous.report : null,
				isLoading: false,
				error: getFriendlyErrorMessage(e),
			}));
		}
	}, [workspaceId, requestKey, fetchReport]);

	useEffect(() => {
		if (workspaceId == null) return;

		let cancelled = false;

		fetchReport()
			.then((report) => {
				if (cancelled) return;

				setLoadState({
					key: requestKey,
					report,
					isLoading: false,
					error: null,
				});
			})
			.catch((e: unknown) => {
				if (cancelled) return;

				setLoadState((previous) => ({
					key: requestKey,
					report:
						previous?.key === requestKey ? previous.report : null,
					isLoading: false,
					error: getFriendlyErrorMessage(e),
				}));
			});

		return () => {
			cancelled = true;
		};
	}, [workspaceId, requestKey, fetchReport]);

	const currentState =
		loadState?.key === requestKey ? loadState : null;

	const report = currentState?.report ?? null;
	const isLoading =
		workspaceId != null && (currentState?.isLoading ?? true);
	const error = currentState?.error ?? null;

	useRealtimeRefresh(DASHBOARD_EVENTS, refresh, {
		enabled: workspaceId != null,
	});

	return { report, isLoading, error, refresh };
}
