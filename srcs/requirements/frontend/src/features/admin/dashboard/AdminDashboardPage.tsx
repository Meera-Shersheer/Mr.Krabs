
import { useState } from "react";
import { getFriendlyErrorMessage } from "../../../api/http";
import {
  Alert,
  Button,
  Card,
  PageHeader,
  StatCard,
} from "../../../components/ui/Primitives";
import { adminDashboardService } from "./adminDashboardService";
import { AdminSpendingChart } from "./AdminSpendingChart";
import { useAdminDashboard } from "./useAdminDashboard";
export function AdminDashboardPage() {
  const {
    summary,
    spending,
    isLoading,
    error,
    refresh,
  } = useAdminDashboard();

  const [downloading, setDownloading] =
    useState<"csv" | "pdf" | null>(null);
  const [downloadError, setDownloadError] =
    useState<string | null>(null);

  const handleExport = async (format: "csv" | "pdf") => {
    setDownloading(format);
    setDownloadError(null);

    try {
      const { blob, filename } =
        await adminDashboardService.export(format);

      const url = URL.createObjectURL(blob);
      const anchor = document.createElement("a");

      anchor.href = url;
      anchor.download =
        filename ?? `admin-dashboard.${format}`;

      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();

      window.setTimeout(() => URL.revokeObjectURL(url), 0);
    } catch (error) {
      setDownloadError(getFriendlyErrorMessage(error));
    } finally {
      setDownloading(null);
    }
  };


  if (isLoading && !summary) {
    return (
      <div className="space-y-4">
        <PageHeader
          title="Platform overview"
          //description="Monitor platform activity and financial trends."
        />
        <Card>
          <p className="text-sm text-ink-500">
            Loading platform overview...
          </p>
        </Card>
      </div>
    );
  }

  if (error && !summary) {
    return (
      <div className="space-y-4">
        <PageHeader
          title="Platform overview"
          //description="Monitor platform activity and financial trends."
        />
        <Alert title="Unable to load dashboard">{error}</Alert>
        <Button onClick={() => void refresh()}>Retry</Button>
      </div>
    );
  }

  if (!summary || !spending) {
    return (
      <div className="space-y-4">
        <PageHeader title="Platform overview" />
        <Card>
          <p className="text-sm text-ink-500">
            No dashboard data is available.
          </p>
        </Card>
      </div>
    );
  }

  const cards = [
    ["Total users", summary.totalUsers],
    ["Active accounts", summary.activeAccounts],
    ["Suspended accounts", summary.suspendedAccounts],
    ["Banned accounts", summary.bannedAccounts],
    ["Total workspaces", summary.totalWorkspaces],
    [
      "Average members per workspace",
      summary.averageMembersPerWorkspace.toFixed(2),
    ],
    ["Active shared goals", summary.activeSharedGoals],
    [
      "Goal completion rate",
      `${summary.goalCompletionRatePercent.toFixed(2)}%`,
    ],
  ] as const;

  return (
    <div className="space-y-6">
      <PageHeader
        title="Platform overview"
        //description="Monitor platform activity and financial trends."
        actions={
          <Button
            variant="secondary"
            onClick={() => void refresh()}
            disabled={isLoading || downloading !== null}
            isLoading={isLoading}
          >
            Refresh
          </Button>
        }
      />

      {error && <Alert title="Dashboard refresh failed">{error}</Alert>}

      <section aria-label="Platform statistics" className="space-y-3">
        <div>
          <h2 className="text-lg font-semibold text-ink-900">
            Platform statistics
          </h2>
          <p className="mt-1 text-sm text-ink-500">
            Current account, workspace, and shared-goal metrics.
          </p>
        </div>

        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          {cards.map(([label, value]) => (
            <StatCard
              key={label}
              label={label}
              value={value}
            />
          ))}
        </div>
      </section>

      <section aria-label="Platform spending" className="space-y-3">
        <div>
          <h2 className="text-lg font-semibold text-ink-900">
            Financial activity
          </h2>
          <p className="mt-1 text-sm text-ink-500">
            Spending trends across the platform.
          </p>
        </div>
        <AdminSpendingChart spending={spending} />
      </section>

      <Card className="space-y-4">
        <div>
          <h2 className="text-lg font-semibold text-ink-900">
            Export platform report
          </h2>
          <p className="mt-1 text-sm text-ink-500">
            Download the platform overview in CSV or PDF format.
          </p>
        </div>

        {downloadError && (
          <Alert title="Export failed">{downloadError}</Alert>
        )}

        <div className="flex flex-wrap gap-2">
          <Button
            variant="secondary"
            onClick={() => void handleExport("csv")}
            disabled={downloading !== null}
            isLoading={downloading === "csv"}
          >
            Export CSV
          </Button>
          <Button
            variant="secondary"
            onClick={() => void handleExport("pdf")}
            disabled={downloading !== null}
            isLoading={downloading === "pdf"}
          >
            Export PDF
          </Button>
        </div>
      </Card>
    </div>
  );
}
