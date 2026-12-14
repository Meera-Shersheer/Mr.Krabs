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
import { formatMoney } from "../../lib/format";
import { usePageClamp, usePaginationState } from "../../lib/usePagination";
import { useAuth } from "../auth/useAuth";
import { useWorkspace } from "../workspaces/useWorkspace";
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
		return (
			<EmptyState
				title="Select a workspace"
				description="Choose a workspace above to manage its saving goals."
				image={BRAND_ASSETS.savingsJar}
			/>
		);
	}

	return <SavingGoalsPageContent key={workspace.id} workspace={workspace} />;
}

type SavingGoalsPageContentProps = {
	workspace: NonNullable<ReturnType<typeof useWorkspace>["workspace"]>;
};

function SavingGoalsPageContent({ workspace }: SavingGoalsPageContentProps) {
	const { user } = useAuth();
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

	const [filters, setFilters] =
		useState<SavingGoalSearchFilters>(DEFAULT_FILTERS);
	const filtersRef = useRef(filters);
	const [searchFormResetKey, setSearchFormResetKey] = useState(0);

	const { goals, result, isLoading, error, refresh, create, update, remove } =
		useSavingGoals(workspaceId, filters, page, pageSize);

	const [editing, setEditing] = useState<SavingGoal | null>(null);
	const [selectedId, setSelectedId] = useState<number | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	usePageClamp(result, page, setCurrentPage);

	const selectedGoal = goals.find((goal) => goal.id === selectedId) ?? null;

	const handleApply = (next: SavingGoalSearchFilters) => {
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

	const handleCreate = async (dto: CreateSavingGoalDto) => {
		await create(dto);
		const filtersWereDefault = Object.keys(DEFAULT_FILTERS).every((key) => {
			const filterKey = key as keyof SavingGoalSearchFilters;
			return filtersRef.current[filterKey] === DEFAULT_FILTERS[filterKey];
		});
		const shouldRefresh = filtersWereDefault && pageRef.current === 1;
		resetFilters();
		if (shouldRefresh) await refresh();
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
		<div className="space-y-6">
			<PageHeader
				title="Saving goals"
				description={`${workspace.name} · Put money aside for the things that matter.`}
				actions={
					result ? <Badge tone="neutral">{result.total} total</Badge> : undefined
				}
			/>

			<Card>
				<div className="mb-4 flex flex-wrap items-center justify-between gap-2">
					<div>
						<h2 className="text-lg">
							{editing ? "Edit saving goal" : "Add saving goal"}
						</h2>
						<p className="mt-1 text-sm text-ink-500">
							{editing
								? "Update the goal and save your changes."
								: "Name the goal and set the amount you want to reach."}
						</p>
					</div>
					{editing && <Badge tone="gold">Editing</Badge>}
				</div>

				{editing ? (
					<SavingGoalForm
						key={editing.id}
						initialValues={editing}
						onSubmit={handleUpdate}
						submitLabel="Save changes"
						onCancel={() => setEditing(null)}
					/>
				) : (
					<SavingGoalForm onSubmit={handleCreate} />
				)}
			</Card>

			<Card>
				<SavingGoalSearchForm
					key={searchFormResetKey}
					initialFilters={DEFAULT_FILTERS}
					onApply={handleApply}
					onReset={resetFilters}
					busy={isLoading}
				/>
			</Card>

			{error && <Alert tone="error">{error}</Alert>}
			{actionError && <Alert tone="error">{actionError}</Alert>}

			<section className="space-y-3">
				<h2 className="text-lg">Goals{result ? ` (${result.total})` : ""}</h2>

				{isLoading ? (
					<SkeletonList rows={5} />
				) : result && result.items.length === 0 ? (
					<EmptyState
						title="No saving goals match these filters"
						description="Start a goal above and watch the jar fill up."
						image={BRAND_ASSETS.savingsJar}
					/>
				) : (
					<Card padding="none" className="overflow-hidden">
						<ul className="divide-y divide-ink-100">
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
								const remaining =
									goal.remainingAmount ??
									Math.max(0, goal.targetAmount - goal.savedAmount);
								const completed = goal.status === "completed" || progress >= 100;

								return (
									<li key={goal.id} className="p-4 sm:p-5">
										<div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
											<div className="min-w-0">
												<div className="flex flex-wrap items-center gap-2">
													<p className="truncate font-semibold text-ink-900">
														{goal.name}
													</p>
													<Badge tone={completed ? "success" : "info"}>
														{completed ? "Completed" : "Active"}
													</Badge>
												</div>
												<p className="mt-1 text-sm text-ink-500">
													{formatMoney(goal.savedAmount)} of{" "}
													{formatMoney(goal.targetAmount)} ·{" "}
													{formatMoney(remaining)} remaining
												</p>
											</div>

											<div className="flex flex-wrap gap-2">
												{canModify(goal, user, workspace) && (
													<>
														<Button
															type="button"
															variant="secondary"
															size="sm"
															onClick={() => setEditing(goal)}
														>
															Edit
														</Button>
														<Button
															type="button"
															variant="danger"
															size="sm"
															onClick={() => handleDelete(goal)}
														>
															Delete
														</Button>
													</>
												)}
												<Button
													type="button"
													variant="ghost"
													size="sm"
													onClick={() =>
														setSelectedId(selectedId === goal.id ? null : goal.id)
													}
												>
													{selectedId === goal.id
														? "Hide contributions"
														: "Contributions"}
												</Button>
											</div>
										</div>

										<ProgressBar className="mt-4" value={progress} label="Saved" />
									</li>
								);
							})}
						</ul>
					</Card>
				)}
			</section>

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
					onPageChange={setCurrentPage}
					onPageSizeChange={changeCurrentPageSize}
					disabled={isLoading}
				/>
			)}
		</div>
	);
}
