import { useEffect, useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { formatMoney } from "../../lib/format";
import { useCategories } from "../categories/useCategories";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { BudgetForm } from "./BudgetForm";
import { useBudgets } from "./useBudgets";
import type { Budget, CreateBudgetDto } from "./types";

export function BudgetsPage() {
	const { workspace } = useWorkspace();
	const workspaceId = workspace?.id ?? null;
	const { budgets, isLoading, error, create, update, remove } = useBudgets(workspaceId);
	const { categories } = useCategories(workspaceId);
	const [editing, setEditing] = useState<Budget | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	// Editing state belongs to the old workspace; drop it when switching.
	useEffect(() => {
		setEditing(null);
	}, [workspaceId]);

	if (!workspace) {
		return <p>Select a workspace to manage its budgets.</p>;
	}

	const handleUpdate = async (dto: CreateBudgetDto) => {
		if (!editing) return;
		await update(editing.id, { ...dto, rowVersion: editing.rowVersion });
		setEditing(null);
	};

	const handleDelete = async (budget: Budget) => {
		if (!window.confirm(`Delete the ${budget.categoryName} budget?`)) return;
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

			<p>
				Budgets are per category and per month. The backend does not return the month
				in the list, so when editing a budget pick its month again.
			</p>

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

			<h3>Budgets</h3>
			{isLoading && <p>Loading...</p>}
			{error && <p role="alert" style={{ color: "red" }}>{error}</p>}
			{actionError && <p role="alert" style={{ color: "red" }}>{actionError}</p>}

			<ul>
				{budgets.map((budget) => (
					<li key={budget.id}>
						<strong>{budget.categoryName}</strong> — limit{" "}
						{formatMoney(budget.monthlyLimit)} — spent {formatMoney(budget.amountSpent)}{" "}
						— remaining {formatMoney(budget.remainingAmount)}
						<button type="button" onClick={() => setEditing(budget)}>
							Edit
						</button>
						<button type="button" onClick={() => handleDelete(budget)}>
							Delete
						</button>
					</li>
				))}
			</ul>
		</div>
	);
}
