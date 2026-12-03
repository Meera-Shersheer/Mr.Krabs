import { useEffect, useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { useAuth } from "../auth/AuthContext";
import { formatDateOnly, formatMoney } from "../../lib/format";
import { useCategories } from "../categories/useCategories";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { canModify } from "../workspaces/permissions";
import { TransactionForm } from "./TransactionForm";
import { useTransactions } from "./useTransactions";
import type { CreateTransactionDto, Transaction } from "./types";

export function TransactionsPage() {
	const { user } = useAuth();
	const { workspace } = useWorkspace();
	const workspaceId = workspace?.id ?? null;
	const { transactions, isLoading, error, create, update, remove } =
		useTransactions(workspaceId);
	const { categories } = useCategories(workspaceId);
	const [editing, setEditing] = useState<Transaction | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	// Editing state belongs to the old workspace; drop it when switching.
	useEffect(() => {
		setEditing(null);
	}, [workspaceId]);

	if (!workspace) {
		return <p>Select a workspace to manage its transactions.</p>;
	}

	const handleUpdate = async (dto: CreateTransactionDto) => {
		if (!editing) return;
		await update(editing.id, { ...dto, rowVersion: editing.rowVersion });
		setEditing(null); // close the edit form after saving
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

			<h3>Transactions</h3>
			{isLoading && <p>Loading...</p>}
			{error && <p role="alert" style={{ color: "red" }}>{error}</p>}
			{actionError && <p role="alert" style={{ color: "red" }}>{actionError}</p>}

			<ul>
				{transactions.map((transaction) => (
					<li key={transaction.id}>
						<strong>{transaction.name}</strong> — {transaction.categoryName} —{" "}
						{formatMoney(transaction.amount)} — {formatDateOnly(transaction.date)} —{" "}
						{transaction.type}
						{canModify(transaction, user, workspace) && (
							<>
								<button type="button" onClick={() => setEditing(transaction)}>
									Edit
								</button>
								<button type="button" onClick={() => handleDelete(transaction)}>
									Delete
								</button>
							</>
						)}
					</li>
				))}
			</ul>
		</div>
	);
}
