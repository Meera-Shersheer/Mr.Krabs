import { useRef, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
import { formatDateOnly, formatMoney, todayLocalISO } from "../../lib/format";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { dashboardService } from "./dashboardService";
import {
	ExpensesByCategoryChart,
	IncomeExpenseChart,
	RunningBalanceChart,
} from "./DashboardCharts";
import { useDashboard } from "./useDashboard";
import type {
	DashboardFilters,
	DashboardReportFormat,
} from "./types";

function defaultFilters(): DashboardFilters {
	const today = todayLocalISO();
	return {
		startDate: `${today.slice(0, 7)}-01`,
		endDate: today,
		categoryId: null,
	};
}

export function DashboardPage() {
	const { workspace } = useWorkspace();
	const workspaceId = workspace?.id ?? null;
	const [filters, setFilters] = useState<DashboardFilters>(defaultFilters);
	const [draft, setDraft] = useState<DashboardFilters>(filters);
	const [filterError, setFilterError] = useState<string | null>(null);
	const [downloading, setDownloading] = useState<DashboardReportFormat | null>(null);
	const [downloadError, setDownloadError] = useState<string | null>(null);
	const reportElement = useRef<HTMLElement | null>(null);
	const { report, isLoading, error, refresh } = useDashboard(
		workspaceId,
		filters
	);

	if (!workspace) {
		return <p>Select a workspace to view its dashboard.</p>;
	}

	const categories = report?.categoryOptions ?? [];
	const selectedCategoryName =
		report?.categoryId != null
			? categories.find((category) => category.categoryId === report.categoryId)
					?.name ?? "Selected category"
			: null;
	const netChange = report
		? report.summary.totalIncome - report.summary.totalExpenses
		: 0;

	const handleApply = (event: React.FormEvent) => {
		event.preventDefault();
		if (!draft.startDate || !draft.endDate) {
			setFilterError("Choose both a start and an end date.");
			return;
		}
		if (draft.startDate > draft.endDate) {
			setFilterError("Start date cannot be after end date.");
			return;
		}
		setFilterError(null);
		setFilters({ ...draft });
	};

	const handleReset = () => {
		const next = defaultFilters();
		setDraft(next);
		setFilters(next);
		setFilterError(null);
	};

	const handleDownload = async (format: DashboardReportFormat) => {
		setDownloading(format);
		setDownloadError(null);
		try {
			if (format === "pdf") {
				if (!reportElement.current) {
					throw new Error("The dashboard report is not ready to export.");
				}
				const { downloadDashboardPdf } = await import("./dashboardPdf");
				await downloadDashboardPdf(
					reportElement.current,
					`dashboard-report-${report?.startDate}-${report?.endDate}.pdf`
				);
				return;
			}

			const { blob, filename } = await dashboardService.downloadCsv(
				workspace.id,
				filters
			);
			const url = URL.createObjectURL(blob);
			const anchor = document.createElement("a");
			anchor.href = url;
			anchor.download = filename ?? "dashboard-report.csv";
			document.body.appendChild(anchor);
			anchor.click();
			anchor.remove();
			window.setTimeout(() => URL.revokeObjectURL(url), 0);
		} catch (e) {
			setDownloadError(
				e instanceof ApiError
					? getFriendlyErrorMessage(e)
					: e instanceof Error
						? e.message
						: "Could not generate the report. Please try again."
			);
		} finally {
			setDownloading(null);
		}
	};

	return (
		<div>
			<h2>Dashboard — {workspace.name}</h2>

			<form onSubmit={handleApply}>
				<div>
					<label htmlFor="dashboard-start-date">From</label>
					<input
						id="dashboard-start-date"
						type="date"
						value={draft.startDate}
						onChange={(event) =>
							setDraft((current) => ({
								...current,
								startDate: event.target.value,
							}))
						}
					/>
				</div>

				<div>
					<label htmlFor="dashboard-end-date">To</label>
					<input
						id="dashboard-end-date"
						type="date"
						value={draft.endDate}
						onChange={(event) =>
							setDraft((current) => ({
								...current,
								endDate: event.target.value,
							}))
						}
					/>
				</div>

				<div>
					<label htmlFor="dashboard-category">Category</label>
					<select
						id="dashboard-category"
						value={draft.categoryId ?? ""}
						onChange={(event) =>
							setDraft((current) => ({
								...current,
								categoryId: event.target.value
									? Number(event.target.value)
									: null,
							}))
						}
					>
						<option value="">All categories</option>
						{categories.map((category) => (
							<option key={category.categoryId} value={category.categoryId}>
								{category.name}
							</option>
						))}
					</select>
				</div>

				<button type="submit" disabled={isLoading}>
					Apply filters
				</button>
				<button type="button" onClick={handleReset} disabled={isLoading}>
					Reset
				</button>
			</form>

			{filterError && <p role="alert" style={{ color: "red" }}>{filterError}</p>}
			{isLoading && <p>Loading dashboard...</p>}
			{error && <p role="alert" style={{ color: "red" }}>{error}</p>}
			{!isLoading && !error && !report && <p>No dashboard data available.</p>}

			{report && (
				<>
					<section ref={reportElement} className="dashboard-report">
						<section data-pdf-section>
							<h3>
								Summary — {formatDateOnly(report.startDate)} to{" "}
								{formatDateOnly(report.endDate)}
							</h3>
							{selectedCategoryName && (
								<p>
									Filtered by category: <strong>{selectedCategoryName}</strong>.
									Workspace balance and savings figures cover the whole workspace.
								</p>
							)}

							<dl>
								<dt>Income</dt>
								<dd>{formatMoney(report.summary.totalIncome)}</dd>
								<dt>Expenses</dt>
								<dd>{formatMoney(report.summary.totalExpenses)}</dd>
								<dt>Net change</dt>
								<dd>{formatMoney(netChange)}</dd>
								<dt>Workspace balance</dt>
								<dd>{formatMoney(report.summary.totalBalance)}</dd>
								<dt>Allocated to saving goals</dt>
								<dd>{formatMoney(report.summary.totalSavings)}</dd>
								<dt>Available to spend</dt>
								<dd>{formatMoney(report.summary.availableToSpend)}</dd>
							</dl>
						</section>

						<IncomeExpenseChart
							periods={report.charts.incomeVsExpenses}
							granularity={report.granularity}
						/>
						<RunningBalanceChart points={report.charts.runningBalance} />
						<ExpensesByCategoryChart
							categories={report.charts.expensesByCategory}
						/>

						<section data-pdf-section>
							<h3>Activity insights</h3>
							<ul>
								<li>
									Top spending category:{" "}
									{report.activityInsights.topSpendingCategory
										? `${report.activityInsights.topSpendingCategory.name} — ${formatMoney(
												report.activityInsights.topSpendingCategory.expense
											)} (${report.activityInsights.topSpendingCategory.percentage}%)`
										: "None"}
								</li>
								<li>
									Completed saving goals:{" "}
									{report.activityInsights.completedSavingGoals}
								</li>
								<li>
									Active saving goals:{" "}
									{report.activityInsights.activeSavingGoals}
								</li>
								<li>Budgets on track: {report.activityInsights.budgetsOnTrack}</li>
								<li>Transactions: {report.activityInsights.transactionCount}</li>
								<li>Categories: {report.activityInsights.categoryCount}</li>
							</ul>
						</section>
					</section>

					<h3>Export report</h3>
					<button
						type="button"
						onClick={() => void handleDownload("csv")}
						disabled={downloading !== null || isLoading}
					>
						{downloading === "csv" ? "Preparing CSV..." : "Download CSV"}
					</button>
					<button
						type="button"
						onClick={() => void handleDownload("pdf")}
						disabled={downloading !== null || isLoading}
					>
						{downloading === "pdf" ? "Preparing PDF..." : "Download PDF"}
					</button>
					<button
						type="button"
						onClick={() => void refresh()}
						disabled={isLoading}
					>
						Refresh
					</button>
					{downloadError && (
						<p role="alert" style={{ color: "red" }}>
							{downloadError}
						</p>
					)}
				</>
			)}
		</div>
	);
}
