import { useEffect, useState } from "react";
import { formatDate, formatMoney } from "../../lib/format";
import { useCategories } from "../categories/useCategories";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { TransactionForm } from "./TransactionForm";
import { useTransactions } from "./useTransactions";
import type { CreateTransactionDto, Transaction } from "./types";

export function TransactionsPage() {
	const { workspace } = useWorkspace();
	const workspaceId = workspace?.id ?? null;
	const { transactions, isLoading, error, create, update, remove } =
		useTransactions(workspaceId);
	const { categories } = useCategories(workspaceId);
	const [editing, setEditing] = useState<Transaction | null>(null);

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
		await remove(transaction.id, transaction.rowVersion);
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
			{error && <p style={{ color: "red" }}>Error: {error}</p>}

			<ul>
				{transactions.map((transaction) => (
					<li key={transaction.id}>
						<strong>{transaction.name}</strong> — {transaction.categoryName} —{" "}
						{formatMoney(transaction.amount)} — {formatDate(transaction.date)} —{" "}
						{transaction.type}
						<button type="button" onClick={() => setEditing(transaction)}>
							Edit
						</button>
						<button type="button" onClick={() => handleDelete(transaction)}>
							Delete
						</button>
					</li>
				))}
			</ul>
		</div>
	);
}
