
import { useState } from "react";
import { getFriendlyErrorMessage } from "../../../api/http";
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
    return <p>Loading platform overview...</p>;
  }

  if (error && !summary) {
    return (
      <section>
        <h2>Admin overview</h2>
        <p role="alert">{error}</p>
        <button type="button" onClick={() => void refresh()}>
          Retry
        </button>
      </section>
    );
  }

  if (!summary || !spending) {
    return <p>No dashboard data is available.</p>;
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
    <section>
      <header>
        <h2>Platform overview</h2>
        <p>Monitor platform activity and financial trends.</p>

        <button
          type="button"
          onClick={() => void refresh()}
          disabled={isLoading || downloading !== null}
        >
          {isLoading ? "Refreshing..." : "Refresh"}
        </button>
      </header>

      {error && <p role="alert">{error}</p>}

      <section aria-label="Platform statistics">
        <h3>Platform statistics</h3>
        <dl>
          {cards.map(([label, value]) => (
            <div key={label}>
              <dt>{label}</dt>
              <dd>{value}</dd>
            </div>
          ))}
        </dl>
      </section>

      <AdminSpendingChart spending={spending} />

      <section>
        <h3>Export platform report</h3>

        <button
          type="button"
          onClick={() => void handleExport("csv")}
          disabled={downloading !== null}
        >
          {downloading === "csv" ? "Preparing CSV..." : "Export CSV"}
        </button>

        <button
          type="button"
          onClick={() => void handleExport("pdf")}
          disabled={downloading !== null}
        >
          {downloading === "pdf" ? "Preparing PDF..." : "Export PDF"}
        </button>

        {downloadError && (
          <p role="alert">{downloadError}</p>
        )}
      </section>
    </section>
  );
}
