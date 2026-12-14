import { useRef, useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import {
	Alert,
	Badge,
	Button,
	Card,
	EmptyState,
	PageHeader,
	ProgressBar,
} from "../../components/ui/Primitives";
import { SkeletonList } from "../../components/ui/Skeletons";
import { Pagination } from "../../components/ui/Pagination";
import { BRAND_ASSETS } from "../../lib/brand";
import { formatDateOnly, formatMoney } from "../../lib/format";
import { usePageClamp, usePaginationState } from "../../lib/usePagination";
import { useCategories } from "../categories/useCategories";
import { useWorkspace } from "../workspaces/useWorkspace";
import { BudgetForm } from "./BudgetForm";
import { BudgetSearchForm } from "./BudgetSearchForm";
import { useBudgets } from "./useBudgets";
import type { Budget, BudgetSearchFilters, CreateBudgetDto } from "./types";

const DEFAULT_FILTERS: BudgetSearchFilters = {
	q: "",
	categoryId: null,
	month: "",
	startMonth: "",
	endMonth: "",
	minLimit: "",
	maxLimit: "",
	minSpent: "",
	maxSpent: "",
	minRemainingAmount: "",
	maxRemainingAmount: "",
	status: "",
	sort: "month",
	direction: "desc",
};

export function BudgetsPage() {
	const { workspace } = useWorkspace();

	if (!workspace) {
		return (
			<EmptyState
				title="Select a workspace"
				description="Choose a workspace above to manage its budgets."
				image={BRAND_ASSETS.dollarFrame}
			/>
		);
	}

	return <BudgetsPageContent key={workspace.id} workspace={workspace} />;
}

type BudgetsPageContentProps = {
	workspace: NonNullable<ReturnType<typeof useWorkspace>["workspace"]>;
};

function BudgetsPageContent({ workspace }: BudgetsPageContentProps) {
	const workspaceId = workspace.id;

	const { page, setPage, pageSize, changePageSize, resetPage } =
		usePaginationState();
	const pageRef = useRef(page);
	const setCurrentPage = (nextPage: number) => {
		pageRef.current = nextPage;
		setPage(nextPage);
	};
	const changeCurrentPageSize = (nextPageSize: number) => {
		pageRef.current = 1;
		changePageSize(nextPageSize);
	};

	const [filters, setFilters] = useState<BudgetSearchFilters>(DEFAULT_FILTERS);
	const filtersRef = useRef(filters);
	const [searchFormResetKey, setSearchFormResetKey] = useState(0);

	const { budgets, result, isLoading, error, refresh, create, update, remove } =
		useBudgets(workspaceId, filters, page, pageSize);

	const { categories } = useCategories(workspaceId);

	const [editing, setEditing] = useState<Budget | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	usePageClamp(result, page, setCurrentPage);

	const handleApply = (next: BudgetSearchFilters) => {
		filtersRef.current = next;
		setFilters(next);
		pageRef.current = 1;
		resetPage();
	};

	const resetFilters = () => {
		filtersRef.current = DEFAULT_FILTERS;
		setFilters(DEFAULT_FILTERS);
		pageRef.current = 1;
		resetPage();
		setSearchFormResetKey((key) => key + 1);
	};

	const handleCreate = async (dto: CreateBudgetDto) => {
		await create(dto);
		const filtersWereDefault = Object.keys(DEFAULT_FILTERS).every((key) => {
			const filterKey = key as keyof BudgetSearchFilters;
			return filtersRef.current[filterKey] === DEFAULT_FILTERS[filterKey];
		});
		const shouldRefresh = filtersWereDefault && pageRef.current === 1;
		resetFilters();
		if (shouldRefresh) await refresh();
	};

	const handleUpdate = async (dto: CreateBudgetDto) => {
		if (!editing) return;

		await update(editing.id, {
			...dto,
			rowVersion: editing.rowVersion,
		});

		setEditing(null);
	};

	const handleDelete = async (budget: Budget) => {
		if (!window.confirm(`Delete the ${budget.categoryName} budget?`)) {
			return;
		}

		setActionError(null);

		try {
			await remove(budget.id, budget.rowVersion);
		} catch (e) {
			setActionError(getFriendlyErrorMessage(e));
		}
	};

	return (
		<div className="space-y-6">
			<PageHeader
				title="Budgets"
				description={`${workspace.name} · Plan a monthly limit for each category.`}
				actions={
					result ? <Badge tone="neutral">{result.total} total</Badge> : undefined
				}
			/>

			<Card>
				<div className="mb-4 flex flex-wrap items-center justify-between gap-2">
					<div>
						<h2 className="text-lg">{editing ? "Edit budget" : "Add budget"}</h2>
						<p className="mt-1 text-sm text-ink-500">
							Budgets are per category and per month.
						</p>
					</div>
					{editing && <Badge tone="gold">Editing</Badge>}
				</div>

				{editing ? (
					<BudgetForm
						key={editing.id}
						categories={categories}
						initialValues={editing}
						onSubmit={handleUpdate}
						submitLabel="Save changes"
						onCancel={() => setEditing(null)}
					/>
				) : (
					<BudgetForm categories={categories} onSubmit={handleCreate} />
				)}
			</Card>

			<Card>
				<BudgetSearchForm
					key={searchFormResetKey}
					categories={categories}
					initialFilters={DEFAULT_FILTERS}
					onApply={handleApply}
					onReset={resetFilters}
					busy={isLoading}
				/>
			</Card>

			{error && <Alert tone="error">{error}</Alert>}
			{actionError && <Alert tone="error">{actionError}</Alert>}

			<section className="space-y-3">
				<h2 className="text-lg">Spending limits{result ? ` (${result.total})` : ""}</h2>

				{isLoading ? (
					<SkeletonList rows={5} />
				) : result && result.items.length === 0 ? (
					<EmptyState
						title="No budgets match these filters"
						description="Create a monthly limit above to keep spending on track."
						image={BRAND_ASSETS.dollarFrame}
					/>
				) : (
					<Card padding="none" className="overflow-hidden">
						<ul className="divide-y divide-ink-100">
							{budgets.map((budget) => {
								const usage =
									budget.usagePercentage ??
									(budget.monthlyLimit > 0
										? (budget.amountSpent / budget.monthlyLimit) * 100
										: 0);
								const overspent = budget.status
									? budget.status === "overspent"
									: usage >= 100;

								return (
									<li key={budget.id} className="p-4 sm:p-5">
										<div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
											<div className="min-w-0">
												<div className="flex flex-wrap items-center gap-2">
													<p className="truncate font-semibold text-ink-900">
														{budget.categoryName}
													</p>
													<Badge tone={overspent ? "danger" : "success"}>
														{overspent ? "Overspent" : "On track"}
													</Badge>
												</div>
												<p className="mt-1 text-sm text-ink-500">
													{formatDateOnly(budget.date)}
												</p>
											</div>

											<div className="flex flex-wrap gap-2">
												<Button
													type="button"
													variant="secondary"
													size="sm"
													onClick={() => setEditing(budget)}
												>
													Edit
												</Button>
												<Button
													type="button"
													variant="danger"
													size="sm"
													onClick={() => handleDelete(budget)}
												>
													Delete
												</Button>
											</div>
										</div>

										<ProgressBar
											className="mt-4"
											value={usage}
											label="Monthly usage"
										/>

										<dl className="mt-4 grid grid-cols-3 gap-3 text-xs">
											<div>
												<dt>Limit</dt>
												<dd className="mt-0.5 text-sm">
													{formatMoney(budget.monthlyLimit)}
												</dd>
											</div>
											<div>
												<dt>Spent</dt>
												<dd className="mt-0.5 text-sm text-danger-600">
													{formatMoney(budget.amountSpent)}
												</dd>
											</div>
											<div>
												<dt>Remaining</dt>
												<dd className="mt-0.5 text-sm">
													{formatMoney(budget.remainingAmount)}
												</dd>
											</div>
										</dl>
									</li>
								);
							})}
						</ul>
					</Card>
				)}
			</section>

			{result && (
				<Pagination
					page={page}
					pageSize={pageSize}
					total={result.total}
					totalPages={result.totalPages}
					onPageChange={setCurrentPage}
					onPageSizeChange={changeCurrentPageSize}
					disabled={isLoading}
				/>
			)}
		</div>
	);
}
