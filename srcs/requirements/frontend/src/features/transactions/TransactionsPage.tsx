
import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { Pagination } from "../../components/ui/Pagination";
import { formatDateOnly, formatMoney } from "../../lib/format";
import { usePageClamp, usePaginationState } from "../../lib/usePagination";
import { useAuth } from "../auth/useAuth";
import { useCategories } from "../categories/useCategories";
import { useWorkspace } from "../workspaces/WorkspaceContext";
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
		return <p>Select a workspace to manage its transactions.</p>;
	}

	return (
		<TransactionsPageContent
			key={workspace.id}
			workspace={workspace}
		/>
	);
}

type TransactionsPageContentProps = {
	workspace: NonNullable<ReturnType<typeof useWorkspace>["workspace"]>;
};

function TransactionsPageContent({
	workspace,
}: TransactionsPageContentProps) {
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
		<div>
			<h2>Transactions — {workspace.name}</h2>

			<h3>{editing ? "Edit transaction" : "Add transaction"}</h3>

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

			<TransactionSearchForm
				categories={categories}
				initialFilters={DEFAULT_FILTERS}
				onApply={handleApply}
				onReset={handleReset}
				busy={isLoading}
			/>

			<h3>Transactions{result ? ` (${result.total})` : ""}</h3>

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
				<p>No transactions match these filters.</p>
			)}

			<ul>
				{transactions.map((transaction) => (
					<li key={transaction.id}>
						<strong>{transaction.name}</strong> — {transaction.categoryName} —{" "}
						{formatMoney(transaction.amount)} —{" "}
						{formatDateOnly(transaction.date)} — {transaction.type}

						{canModify(transaction, user, workspace) && (
							<>
								<button
									type="button"
									onClick={() => setEditing(transaction)}
								>
									Edit
								</button>

								<button
									type="button"
									onClick={() => handleDelete(transaction)}
								>
									Delete
								</button>
							</>
						)}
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
