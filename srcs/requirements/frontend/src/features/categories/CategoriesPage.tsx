import { useRef, useState } from "react";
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
import { usePageClamp, usePaginationState } from "../../lib/usePagination";
import { useAuth } from "../auth/useAuth";
import { useWorkspace } from "../workspaces/useWorkspace";
import { canModify } from "../workspaces/permissions";
import { CategoryForm } from "./CategoryForm";
import { CategorySearchForm } from "./CategorySearchForm";
import { useCategories } from "./useCategories";
import type { Category, CategorySearchFilters, CreateCategoryDto } from "./types";

const DEFAULT_FILTERS: CategorySearchFilters = {
	q: "",
	used: null,
	sort: "name",
	direction: "asc",
};

export function CategoriesPage() {
	const { workspace } = useWorkspace();

	if (!workspace) {
		return (
			<EmptyState
				title="Select a workspace"
				description="Choose a workspace above to manage its categories."
				image={BRAND_ASSETS.dollarBill}
			/>
		);
	}

	return <CategoriesPageContent key={workspace.id} workspace={workspace} />;
}

type CategoriesPageContentProps = {
	workspace: NonNullable<ReturnType<typeof useWorkspace>["workspace"]>;
};

function CategoriesPageContent({ workspace }: CategoriesPageContentProps) {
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

	const [filters, setFilters] = useState<CategorySearchFilters>(DEFAULT_FILTERS);
	const filtersRef = useRef(filters);
	const [searchFormResetKey, setSearchFormResetKey] = useState(0);

	const {
		categories,
		result,
		isLoading,
		error,
		refresh,
		create,
		update,
		remove,
	} =
		useCategories(workspaceId, filters, page, pageSize);

	const [editing, setEditing] = useState<Category | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	usePageClamp(result, page, setCurrentPage);

	const handleApply = (next: CategorySearchFilters) => {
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

	const handleCreate = async (dto: CreateCategoryDto) => {
		await create(dto);
		const filtersWereDefault = Object.keys(DEFAULT_FILTERS).every((key) => {
			const filterKey = key as keyof CategorySearchFilters;
			return filtersRef.current[filterKey] === DEFAULT_FILTERS[filterKey];
		});
		const shouldRefresh = filtersWereDefault && pageRef.current === 1;
		resetFilters();
		if (shouldRefresh) await refresh();
	};

	const handleUpdate = async (dto: CreateCategoryDto) => {
		if (!editing) return;

		await update(editing.id, {
			...dto,
			rowVersion: editing.rowVersion,
		});

		setEditing(null);
	};

	const handleDelete = async (category: Category) => {
		if (!window.confirm(`Delete category "${category.name}"?`)) return;

		setActionError(null);

		try {
			await remove(category.id, category.rowVersion);
		} catch (e) {
			setActionError(getFriendlyErrorMessage(e));
		}
	};

	return (
		<div className="space-y-6">
			<PageHeader
				title="Categories"
				description={`${workspace.name} · Group your spending so reports make sense.`}
				actions={
					result ? <Badge tone="neutral">{result.total} total</Badge> : undefined
				}
			/>

			<Card>
				<div className="mb-4 flex flex-wrap items-center justify-between gap-2">
					<div>
						<h2 className="text-lg">
							{editing ? "Edit category" : "Add category"}
						</h2>
						<p className="mt-1 text-sm text-ink-500">
							{editing
								? "Rename this category and save."
								: "Every transaction belongs to one category."}
						</p>
					</div>
					{editing && <Badge tone="gold">Editing</Badge>}
				</div>

				{editing ? (
					<CategoryForm
						key={editing.id}
						initialValues={editing}
						onSubmit={handleUpdate}
						submitLabel="Save changes"
						onCancel={() => setEditing(null)}
					/>
				) : (
					<CategoryForm onSubmit={handleCreate} />
				)}
			</Card>

			<Card>
				<CategorySearchForm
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
				<h2 className="text-lg">Categories{result ? ` (${result.total})` : ""}</h2>

				{isLoading ? (
					<SkeletonList rows={5} />
				) : result && result.items.length === 0 ? (
					<EmptyState
						title="No categories match these filters"
						description="Try clearing the filters or add a category above."
						image={BRAND_ASSETS.dollarBill}
					/>
				) : (
					<Card padding="none" className="overflow-hidden">
						<ul className="divide-y divide-ink-100">
							{categories.map((category) => (
								<li
									key={category.id}
									className="flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:justify-between sm:p-5"
								>
									<div className="flex min-w-0 items-center gap-3">
										<img
											src={BRAND_ASSETS.coin}
											alt=""
											aria-hidden="true"
											loading="lazy"
											className="h-9 w-9 shrink-0 rounded-full object-contain ring-1 ring-brand-200"
										/>
										<div className="min-w-0">
											<p className="truncate font-semibold text-ink-900">
												{category.name}
											</p>
											<p className="mt-0.5 text-sm text-ink-500">
												{category.transactionCount != null
													? `${category.transactionCount} transaction${
															category.transactionCount === 1 ? "" : "s"
														}`
													: "No usage data"}
											</p>
										</div>
									</div>

									{canModify(category, user, workspace) && (
										<div className="flex flex-wrap gap-2">
											<Button
												type="button"
												variant="secondary"
												size="sm"
												onClick={() => setEditing(category)}
											>
												Edit
											</Button>
											<Button
												type="button"
												variant="danger"
												size="sm"
												onClick={() => handleDelete(category)}
											>
												Delete
											</Button>
										</div>
									)}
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
					onPageChange={setCurrentPage}
					onPageSizeChange={changeCurrentPageSize}
					disabled={isLoading}
				/>
			)}
		</div>
	);
}
