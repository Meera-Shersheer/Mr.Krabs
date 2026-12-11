
import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { Pagination } from "../../components/ui/Pagination";
import { formatDateOnly, formatMoney } from "../../lib/format";
import { usePageClamp, usePaginationState } from "../../lib/usePagination";
import { useCategories } from "../categories/useCategories";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { BudgetForm } from "./BudgetForm";
import { BudgetSearchForm } from "./BudgetSearchForm";
import { useBudgets } from "./useBudgets";
import type {
	Budget,
	BudgetSearchFilters,
	CreateBudgetDto,
} from "./types";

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
		return <p>Select a workspace to manage its budgets.</p>;
	}

	return (
		<BudgetsPageContent
			key={workspace.id}
			workspace={workspace}
		/>
	);
}

type BudgetsPageContentProps = {
	workspace: NonNullable<ReturnType<typeof useWorkspace>["workspace"]>;
};

function BudgetsPageContent({ workspace }: BudgetsPageContentProps) {
	const workspaceId = workspace.id;

	const { page, setPage, pageSize, changePageSize, resetPage } =
		usePaginationState();

	const [filters, setFilters] =
		useState<BudgetSearchFilters>(DEFAULT_FILTERS);

	const { budgets, result, isLoading, error, create, update, remove } =
		useBudgets(workspaceId, filters, page, pageSize);

	const { categories } = useCategories(workspaceId);

	const [editing, setEditing] = useState<Budget | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	usePageClamp(result, page, setPage);

	const handleApply = (next: BudgetSearchFilters) => {
		setFilters(next);
		resetPage();
	};

	const handleReset = () => {
		setFilters(DEFAULT_FILTERS);
		resetPage();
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
		<div>
			<h2>Budgets — {workspace.name}</h2>

			<p>Budgets are per category and per month.</p>

			<h3>{editing ? "Edit budget" : "Add budget"}</h3>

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
				<BudgetForm categories={categories} onSubmit={create} />
			)}

			<BudgetSearchForm
				categories={categories}
				initialFilters={DEFAULT_FILTERS}
				onApply={handleApply}
				onReset={handleReset}
				busy={isLoading}
			/>

			<h3>Budgets{result ? ` (${result.total})` : ""}</h3>

			{isLoading && <p>Loading...</p>}

			{error && (
				<p role="alert" style={{ color: "red" }}>
					{error}
				</p>
			)}

			{actionError && (
				<p role="alert" style={{ color: "red" }}>
					{actionError}
				</p>
			)}

			{!isLoading && result && result.items.length === 0 && (
				<p>No budgets match these filters.</p>
			)}

			<ul>
				{budgets.map((budget) => (
					<li key={budget.id}>
						<strong>{budget.categoryName}</strong> —{" "}
						{formatDateOnly(budget.date)} — limit{" "}
						{formatMoney(budget.monthlyLimit)} — spent{" "}
						{formatMoney(budget.amountSpent)} — remaining{" "}
						{formatMoney(budget.remainingAmount)}
						{budget.usagePercentage != null && (
							<> — {Math.round(budget.usagePercentage)}% used</>
						)}
						{budget.status && (
							<>
								{" "}
								— {budget.status === "overspent" ? "Overspent" : "On track"}
							</>
						)}
						<button type="button" onClick={() => setEditing(budget)}>
							Edit
						</button>
						<button type="button" onClick={() => handleDelete(budget)}>
							Delete
						</button>
					</li>
				))}
			</ul>

			{result && (
				<Pagination
					page={page}
					pageSize={pageSize}
					total={result.total}
					totalPages={result.totalPages}
					onPageChange={setPage}
					onPageSizeChange={changePageSize}
					disabled={isLoading}
				/>
			)}
		</div>
	);
}
