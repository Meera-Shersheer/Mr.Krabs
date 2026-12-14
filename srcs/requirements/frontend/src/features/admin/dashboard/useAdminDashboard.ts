import { useCallback, useEffect, useState } from "react";
import { getFriendlyErrorMessage } from "../../../api/http";
import { adminDashboardService } from "./adminDashboardService";
import type {
  AdminDashboardSummary,
  AdminDashboardSpending,
} from "./types";
import { useRealtimeRefresh } from "../../realtime/useRealtimeRefresh";
import { ADMIN_DASHBOARD_EVENTS } from "../../realtime/hubEvents";

interface AdminDashboardData {
  summary: AdminDashboardSummary;
  spending: AdminDashboardSpending;
}

export function useAdminDashboard() {
  const [data, setData] = useState<AdminDashboardData | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [isRefreshing, setIsRefreshing] = useState(false);

  const fetchDashboard = useCallback(async (): Promise<AdminDashboardData> => {
    const [summary, spending] = await Promise.all([
      adminDashboardService.getSummary(),
      adminDashboardService.getSpending(),
    ]);

    return { summary, spending };
  }, []);

  useEffect(() => {
    let cancelled = false;

    fetchDashboard()
      .then((result) => {
        if (!cancelled) {
          setData(result);
          setError(null);
        }
      })
      .catch((err: unknown) => {
        if (!cancelled) {
          setError(getFriendlyErrorMessage(err));
        }
      });

    return () => {
      cancelled = true;
    };
  }, [fetchDashboard]);

  const refresh = useCallback(async () => {
    setIsRefreshing(true);

    try {
      const result = await fetchDashboard();
      setData(result);
      setError(null);
    } catch (err) {
      setError(getFriendlyErrorMessage(err));
    } finally {
      setIsRefreshing(false);
    }
  }, [fetchDashboard]);

  useRealtimeRefresh(ADMIN_DASHBOARD_EVENTS, refresh);

  return {
    summary: data?.summary ?? null,
    spending: data?.spending ?? null,
    isLoading: (data === null && error === null) || isRefreshing,
    error,
    refresh,
  };
}