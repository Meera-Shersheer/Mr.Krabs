import { useRef, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
import {
	Alert,
	Badge,
	Button,
	Card,
	EmptyState,
	Field,
	Input,
	PageHeader,
	Select,
	StatCard,
} from "../../components/ui/Primitives";
import { DashboardSkeleton } from "../../components/ui/Skeletons";
import { BRAND_ASSETS } from "../../lib/brand";
import { formatDateOnly, formatMoney, todayLocalISO } from "../../lib/format";
import { useWorkspace } from "../workspaces/useWorkspace";
import { dashboardService } from "./dashboardService";
import {
	ExpensesByCategoryChart,
	IncomeExpenseChart,
	RunningBalanceChart,
} from "./DashboardCharts";
import { useDashboard } from "./useDashboard";
import type { DashboardFilters, DashboardReportFormat } from "./types";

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
	const { report, isLoading, error, refresh } = useDashboard(workspaceId, filters);

	if (!workspace) {
		return (
			<EmptyState
				title="Select a workspace"
				description="Choose a workspace above to view its dashboard."
				image={BRAND_ASSETS.analytics}
			/>
		);
	}

	const categories = report?.categoryOptions ?? [];
	const selectedCategoryName =
		report?.categoryId != null
			? categories.find((category) => category.categoryId === report.categoryId)?.name ??
				"Selected category"
			: null;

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

	const available = report?.summary.availableToSpend ?? 0;

	return (
		<div className="space-y-6">
			<PageHeader
				title="Dashboard"
				description={`${workspace.name} · See where the money came from and where it went.`}
				actions={<Badge tone="gold">Period report</Badge>}
			/>

			<Card>
				<form onSubmit={handleApply} className="space-y-4">
					<div>
						<h2 className="text-lg">Report period</h2>
						<p className="mt-1 text-sm text-ink-500">
							Pick a date range and optionally focus on one category.
						</p>
					</div>

					<div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
						<Field label="From" htmlFor="dashboard-start-date">
							<Input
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
						</Field>

						<Field label="To" htmlFor="dashboard-end-date">
							<Input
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
						</Field>

						<Field label="Category" htmlFor="dashboard-category">
							<Select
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
							</Select>
						</Field>
					</div>

					<div className="flex flex-wrap gap-2">
						<Button type="submit" isLoading={isLoading}>
							Apply filters
						</Button>
						<Button
							type="button"
							variant="secondary"
							onClick={handleReset}
							disabled={isLoading}
						>
							Reset
						</Button>
					</div>
				</form>
			</Card>

			{filterError && <Alert tone="error">{filterError}</Alert>}
			{error && <Alert tone="error">{error}</Alert>}
			{isLoading && report && (
				<Badge tone="info" className="w-fit">
					Refreshing report…
				</Badge>
			)}

			{isLoading && !report && <DashboardSkeleton showHeader={false} />}

			{!isLoading && !error && !report && (
				<EmptyState
					title="No dashboard data available"
					description="Add a few transactions and then apply a date range to see the report."
					image={BRAND_ASSETS.analytics}
				/>
			)}

			{report && (
				<>
					<section ref={reportElement} className="space-y-5">
						<div className="flex flex-wrap items-end justify-between gap-2">
							<div>
								<h2 className="text-lg">Summary</h2>
								<p className="mt-1 text-sm text-ink-500">
									{formatDateOnly(report.startDate)} to{" "}
									{formatDateOnly(report.endDate)}
								</p>
							</div>
							{selectedCategoryName && (
								<Badge tone="gold">Filtered by {selectedCategoryName}</Badge>
							)}
						</div>

						{selectedCategoryName && (
							<p className="text-xs text-ink-500">
								Workspace balance and savings figures cover the whole workspace.
							</p>
						)}

						<div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-5">
							<StatCard
								label="Income"
								value={formatMoney(report.summary.totalIncome)}
								tone="success"
								icon={BRAND_ASSETS.coin}
							/>
							<StatCard
								label="Expenses"
								value={formatMoney(report.summary.totalExpenses)}
								tone="danger"
								icon={BRAND_ASSETS.clawSmall}
							/>
							<StatCard
								label="Workspace balance"
								value={formatMoney(report.summary.totalBalance)}
								tone="info"
								icon={BRAND_ASSETS.dollarBill}
							/>
							<StatCard
								label="Allocated to saving goals"
								value={formatMoney(report.summary.totalSavings)}
								tone="gold"
								icon={BRAND_ASSETS.savingsIcon}
							/>
							<StatCard
								label="Available to spend"
								value={formatMoney(report.summary.availableToSpend)}
								tone={available < 0 ? "danger" : "success"}
								icon={BRAND_ASSETS.savingsJar}
							/>
						</div>

						<div className="grid gap-5 xl:grid-cols-2">
							<Card>
								<IncomeExpenseChart
									periods={report.charts.incomeVsExpenses}
									granularity={report.granularity}
								/>
							</Card>
							<Card>
								<RunningBalanceChart points={report.charts.runningBalance} />
							</Card>
							<Card className="xl:col-span-2">
								<ExpensesByCategoryChart
									categories={report.charts.expensesByCategory}
								/>
							</Card>
						</div>

						<Card>
							<h2 className="text-lg">Activity insights</h2>
							<dl className="mt-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
								<div className="rounded-xl bg-sand-50 p-3">
									<dt>Top spending category</dt>
									<dd className="mt-1 text-sm">
										{report.activityInsights.topSpendingCategory
											? `${report.activityInsights.topSpendingCategory.name} — ${formatMoney(
													report.activityInsights.topSpendingCategory.expense
												)} (${report.activityInsights.topSpendingCategory.percentage}%)`
											: "None"}
									</dd>
								</div>
								<div className="rounded-xl bg-sand-50 p-3">
									<dt>Completed saving goals</dt>
									<dd className="mt-1 text-sm text-money-700">
										{report.activityInsights.completedSavingGoals}
									</dd>
								</div>
								<div className="rounded-xl bg-sand-50 p-3">
									<dt>Active saving goals</dt>
									<dd className="mt-1 text-sm text-info-700">
										{report.activityInsights.activeSavingGoals}
									</dd>
								</div>
								<div className="rounded-xl bg-sand-50 p-3">
									<dt>Budgets on track</dt>
									<dd className="mt-1 text-sm">{report.activityInsights.budgetsOnTrack}</dd>
								</div>
								<div className="rounded-xl bg-sand-50 p-3">
									<dt>Transactions</dt>
									<dd className="mt-1 text-sm">
										{report.activityInsights.transactionCount}
									</dd>
								</div>
								<div className="rounded-xl bg-sand-50 p-3">
									<dt>Categories</dt>
									<dd className="mt-1 text-sm">{report.activityInsights.categoryCount}</dd>
								</div>
							</dl>
						</Card>
					</section>

					<Card>
						<div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
							<div>
								<h2 className="text-lg">Export report</h2>
								<p className="mt-1 text-sm text-ink-500">
									Download the numbers for your records or share the PDF.
								</p>
							</div>
							<div className="flex flex-wrap gap-2">
								<Button
									type="button"
									variant="secondary"
									onClick={() => void handleDownload("csv")}
									isLoading={downloading === "csv"}
									disabled={downloading !== null || isLoading}
								>
									{downloading === "csv" ? "Preparing CSV..." : "Download CSV"}
								</Button>
								<Button
									type="button"
									variant="secondary"
									onClick={() => void handleDownload("pdf")}
									isLoading={downloading === "pdf"}
									disabled={downloading !== null || isLoading}
								>
									{downloading === "pdf" ? "Preparing PDF..." : "Download PDF"}
								</Button>
								<Button
									type="button"
									onClick={() => void refresh()}
									disabled={isLoading}
								>
									Refresh
								</Button>
							</div>
						</div>

						{downloadError && (
							<Alert tone="error" className="mt-4">
								{downloadError}
							</Alert>
						)}
					</Card>
				</>
			)}
		</div>
	);
}
