import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import {
	Alert,
	Badge,
	Button,
	Card,
	EmptyState,
	PageHeader,
} from "../../components/ui/Primitives";
import { SkeletonList } from "../../components/ui/Skeletons";
import { Pagination } from "../../components/ui/Pagination";
import { BRAND_ASSETS } from "../../lib/brand";
import { cn } from "../../lib/cn";
import { formatDateOnly, formatMoney } from "../../lib/format";
import { usePageClamp, usePaginationState } from "../../lib/usePagination";
import { useAuth } from "../auth/useAuth";
import { useCategories } from "../categories/useCategories";
import { useWorkspace } from "../workspaces/useWorkspace";
import { canModify } from "../workspaces/permissions";
import { TransactionForm } from "./TransactionForm";
import { TransactionSearchForm } from "./TransactionSearchForm";
import { useTransactions } from "./useTransactions";
import type {
	CreateTransactionDto,
	Transaction,
	TransactionSearchFilters,
} from "./types";

const DEFAULT_FILTERS: TransactionSearchFilters = {
	q: "",
	startDate: "",
	endDate: "",
	categoryId: null,
	type: "",
	minAmount: "",
	maxAmount: "",
	sort: "date",
	direction: "desc",
};

export function TransactionsPage() {
	const { workspace } = useWorkspace();

	if (!workspace) {
		return (
			<EmptyState
				title="Select a workspace"
				description="Choose a workspace above to see its transactions."
				image={BRAND_ASSETS.coin}
			/>
		);
	}

	return <TransactionsPageContent key={workspace.id} workspace={workspace} />;
}

type TransactionsPageContentProps = {
	workspace: NonNullable<ReturnType<typeof useWorkspace>["workspace"]>;
};

function TransactionsPageContent({ workspace }: TransactionsPageContentProps) {
	const { user } = useAuth();
	const workspaceId = workspace.id;

	const { page, setPage, pageSize, changePageSize, resetPage } =
		usePaginationState();

	const [filters, setFilters] =
		useState<TransactionSearchFilters>(DEFAULT_FILTERS);

	const { transactions, result, isLoading, error, create, update, remove } =
		useTransactions(workspaceId, filters, page, pageSize);

	const { categories } = useCategories(workspaceId);

	const [editing, setEditing] = useState<Transaction | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	usePageClamp(result, page, setPage);

	const handleApply = (next: TransactionSearchFilters) => {
		setFilters(next);
		resetPage();
	};

	const handleReset = () => {
		setFilters(DEFAULT_FILTERS);
		resetPage();
	};

	const handleUpdate = async (dto: CreateTransactionDto) => {
		if (!editing) return;

		await update(editing.id, {
			...dto,
			rowVersion: editing.rowVersion,
		});

		setEditing(null);
	};

	const handleDelete = async (transaction: Transaction) => {
		if (!window.confirm("Delete this transaction?")) return;

		setActionError(null);

		try {
			await remove(transaction.id, transaction.rowVersion);
		} catch (e) {
			setActionError(getFriendlyErrorMessage(e));
		}
	};

	return (
		<div className="space-y-6">
			<PageHeader
				title="Transactions"
				description={`${workspace.name} · Track every dollar in and out.`}
				actions={
					result ? <Badge tone="neutral">{result.total} total</Badge> : undefined
				}
			/>

			<Card>
				<div className="mb-4 flex flex-wrap items-center justify-between gap-2">
					<div>
						<h2 className="text-lg">
							{editing ? "Edit transaction" : "Add transaction"}
						</h2>
						<p className="mt-1 text-sm text-ink-500">
							{editing
								? "Update the details and save your changes."
								: "Log money coming in or going out."}
						</p>
					</div>
					{editing && <Badge tone="gold">Editing</Badge>}
				</div>

				{editing ? (
					<TransactionForm
						key={editing.id}
						categories={categories}
						initialValues={editing}
						onSubmit={handleUpdate}
						submitLabel="Save changes"
						onCancel={() => setEditing(null)}
					/>
				) : (
					<TransactionForm categories={categories} onSubmit={create} />
				)}
			</Card>

			<Card>
				<TransactionSearchForm
					categories={categories}
					initialFilters={DEFAULT_FILTERS}
					onApply={handleApply}
					onReset={handleReset}
					busy={isLoading}
				/>
			</Card>

			{error && <Alert tone="error">{error}</Alert>}
			{actionError && <Alert tone="error">{actionError}</Alert>}

			<section className="space-y-3">
				<div className="flex flex-wrap items-center justify-between gap-2">
					<h2 className="text-lg">
						Transactions{result ? ` (${result.total})` : ""}
					</h2>
					<span className="text-xs text-ink-500">Sorted from your filters</span>
				</div>

				{isLoading ? (
					<SkeletonList rows={5} />
				) : result && result.items.length === 0 ? (
					<EmptyState
						title="No transactions match these filters"
						description="Try clearing the filters or add your first transaction above."
						image={BRAND_ASSETS.coin}
					/>
				) : (
					<Card padding="none" className="overflow-hidden">
						<ul className="divide-y divide-ink-100">
							{transactions.map((transaction) => (
								<li
									key={transaction.id}
									className="flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:justify-between sm:p-5"
								>
									<div className="min-w-0">
										<div className="flex flex-wrap items-center gap-2">
											<span className="truncate font-semibold text-ink-900">
												{transaction.name}
											</span>
											<Badge
												tone={
													transaction.type === "Income" ? "success" : "danger"
												}
											>
												{transaction.type}
											</Badge>
										</div>
										<p className="mt-1 text-sm text-ink-500">
											{transaction.categoryName} · {formatDateOnly(transaction.date)}
										</p>
									</div>

									<div className="flex flex-wrap items-center justify-between gap-3 sm:justify-end">
										<span
											className={cn(
												"text-base font-bold tabular-nums",
												transaction.type === "Income"
													? "text-money-700"
													: "text-danger-600"
											)}
										>
											{transaction.type === "Income" ? "+" : "−"}
											{formatMoney(transaction.amount)}
										</span>

										{canModify(transaction, user, workspace) && (
											<div className="flex flex-wrap gap-2">
												<Button
													type="button"
													variant="secondary"
													size="sm"
													onClick={() => setEditing(transaction)}
												>
													Edit
												</Button>
												<Button
													type="button"
													variant="danger"
													size="sm"
													onClick={() => handleDelete(transaction)}
												>
													Delete
												</Button>
											</div>
										)}
									</div>
								</li>
							))}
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
					onPageChange={setPage}
					onPageSizeChange={changePageSize}
					disabled={isLoading}
				/>
			)}
		</div>
	);
}
