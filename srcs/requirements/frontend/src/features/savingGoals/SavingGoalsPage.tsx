
import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { Pagination } from "../../components/ui/Pagination";
import { formatMoney } from "../../lib/format";
import { usePageClamp, usePaginationState } from "../../lib/usePagination";
import { useAuth } from "../auth/useAuth";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { canModify } from "../workspaces/permissions";
import { SavingGoalContributions } from "./SavingGoalContributions";
import { SavingGoalForm } from "./SavingGoalForm";
import { SavingGoalSearchForm } from "./SavingGoalSearchForm";
import { useSavingGoals } from "./useSavingGoals";
import type {
	CreateSavingGoalDto,
	SavingGoal,
	SavingGoalSearchFilters,
} from "./types";

const DEFAULT_FILTERS: SavingGoalSearchFilters = {
	q: "",
	status: "",
	minTargetAmount: "",
	maxTargetAmount: "",
	minSavedAmount: "",
	maxSavedAmount: "",
	minRemainingAmount: "",
	maxRemainingAmount: "",
	minCompletionPercentage: "",
	maxCompletionPercentage: "",
	sort: "name",
	direction: "asc",
};

export function SavingGoalsPage() {
	const { workspace } = useWorkspace();

	if (!workspace) {
		return <p>Select a workspace to manage its saving goals.</p>;
	}

	return (
		<SavingGoalsPageContent
			key={workspace.id}
			workspace={workspace}
		/>
	);
}

type SavingGoalsPageContentProps = {
	workspace: NonNullable<ReturnType<typeof useWorkspace>["workspace"]>;
};

function SavingGoalsPageContent({ workspace }: SavingGoalsPageContentProps) {
	const { user } = useAuth();
	const workspaceId = workspace.id;

	const { page, setPage, pageSize, changePageSize, resetPage } =
		usePaginationState();

	const [filters, setFilters] =
		useState<SavingGoalSearchFilters>(DEFAULT_FILTERS);

	const { goals, result, isLoading, error, refresh, create, update, remove } =
		useSavingGoals(workspaceId, filters, page, pageSize);

	const [editing, setEditing] = useState<SavingGoal | null>(null);
	const [selectedId, setSelectedId] = useState<number | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	usePageClamp(result, page, setPage);

	const selectedGoal = goals.find((goal) => goal.id === selectedId) ?? null;

	const handleApply = (next: SavingGoalSearchFilters) => {
		setFilters(next);
		resetPage();
	};

	const handleReset = () => {
		setFilters(DEFAULT_FILTERS);
		resetPage();
	};

	const handleUpdate = async (dto: CreateSavingGoalDto) => {
		if (!editing) return;

		await update(editing.id, {
			...dto,
			rowVersion: editing.rowVersion,
		});

		setEditing(null);
	};

	const handleDelete = async (goal: SavingGoal) => {
		if (!window.confirm(`Delete saving goal "${goal.name}" and its contributions?`)) {
			return;
		}

		setActionError(null);

		try {
			await remove(goal.id, goal.rowVersion);

			if (selectedId === goal.id) {
				setSelectedId(null);
			}
		} catch (e) {
			setActionError(getFriendlyErrorMessage(e));
		}
	};

	return (
		<div>
			<h2>Saving goals — {workspace.name}</h2>

			<h3>{editing ? "Edit saving goal" : "Add saving goal"}</h3>

			{editing ? (
				<SavingGoalForm
					key={editing.id}
					initialValues={editing}
					onSubmit={handleUpdate}
					submitLabel="Save changes"
					onCancel={() => setEditing(null)}
				/>
			) : (
				<SavingGoalForm onSubmit={create} />
			)}

			<SavingGoalSearchForm
				initialFilters={DEFAULT_FILTERS}
				onApply={handleApply}
				onReset={handleReset}
				busy={isLoading}
			/>

			<h3>Saving goals{result ? ` (${result.total})` : ""}</h3>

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
				<p>No saving goals match these filters.</p>
			)}

			<ul>
				{goals.map((goal) => {
					const progress =
						goal.completionPercentage != null
							? Math.round(goal.completionPercentage)
							: goal.targetAmount > 0
								? Math.min(
										100,
										Math.round((goal.savedAmount / goal.targetAmount) * 100)
									)
								: 0;

					return (
						<li key={goal.id}>
							<strong>{goal.name}</strong> — {formatMoney(goal.savedAmount)} /{" "}
							{formatMoney(goal.targetAmount)} ({progress}%)

							{goal.remainingAmount != null && (
								<> — remaining {formatMoney(goal.remainingAmount)}</>
							)}

							{goal.status && (
								<>
									{" "}
									— {goal.status === "completed" ? "Completed" : "Active"}
								</>
							)}

							{canModify(goal, user, workspace) && (
								<>
									<button type="button" onClick={() => setEditing(goal)}>
										Edit
									</button>

									<button type="button" onClick={() => handleDelete(goal)}>
										Delete
									</button>
								</>
							)}

							<button
								type="button"
								onClick={() =>
									setSelectedId(selectedId === goal.id ? null : goal.id)
								}
							>
								{selectedId === goal.id
									? "Hide contributions"
									: "Contributions"}
							</button>
						</li>
					);
				})}
			</ul>

			{selectedGoal && (
				<SavingGoalContributions
					key={selectedGoal.id}
					workspaceId={workspace.id}
					goal={selectedGoal}
					onChanged={refresh}
				/>
			)}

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
