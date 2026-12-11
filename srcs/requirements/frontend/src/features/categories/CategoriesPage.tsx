
import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { Pagination } from "../../components/ui/Pagination";
import { usePageClamp, usePaginationState } from "../../lib/usePagination";
import { useAuth } from "../auth/useAuth";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { canModify } from "../workspaces/permissions";
import { CategoryForm } from "./CategoryForm";
import { CategorySearchForm } from "./CategorySearchForm";
import { useCategories } from "./useCategories";
import type {
	Category,
	CategorySearchFilters,
	CreateCategoryDto,
} from "./types";

const DEFAULT_FILTERS: CategorySearchFilters = {
	q: "",
	used: null,
	sort: "name",
	direction: "asc",
};

export function CategoriesPage() {
	const { workspace } = useWorkspace();

	if (!workspace) {
		return <p>Select a workspace to manage its categories.</p>;
	}

	return (
		<CategoriesPageContent
			key={workspace.id}
			workspace={workspace}
		/>
	);
}

type CategoriesPageContentProps = {
	workspace: NonNullable<ReturnType<typeof useWorkspace>["workspace"]>;
};

function CategoriesPageContent({ workspace }: CategoriesPageContentProps) {
	const { user } = useAuth();
	const workspaceId = workspace.id;

	const { page, setPage, pageSize, changePageSize, resetPage } =
		usePaginationState();

	const [filters, setFilters] =
		useState<CategorySearchFilters>(DEFAULT_FILTERS);

	const { categories, result, isLoading, error, create, update, remove } =
		useCategories(workspaceId, filters, page, pageSize);

	const [editing, setEditing] = useState<Category | null>(null);
	const [actionError, setActionError] = useState<string | null>(null);

	usePageClamp(result, page, setPage);

	const handleApply = (next: CategorySearchFilters) => {
		setFilters(next);
		resetPage();
	};

	const handleReset = () => {
		setFilters(DEFAULT_FILTERS);
		resetPage();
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
		<div>
			<h2>Categories — {workspace.name}</h2>

			<h3>{editing ? "Edit category" : "Add category"}</h3>

			{editing ? (
				<CategoryForm
					key={editing.id}
					initialValues={editing}
					onSubmit={handleUpdate}
					submitLabel="Save changes"
					onCancel={() => setEditing(null)}
				/>
			) : (
				<CategoryForm onSubmit={create} />
			)}

			<CategorySearchForm
				initialFilters={DEFAULT_FILTERS}
				onApply={handleApply}
				onReset={handleReset}
				busy={isLoading}
			/>

			<h3>Categories{result ? ` (${result.total})` : ""}</h3>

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
				<p>No categories match these filters.</p>
			)}

			<ul>
				{categories.map((category) => (
					<li key={category.id}>
						{category.name}

						{category.transactionCount != null && (
							<>
								{" "}
								— {category.transactionCount} transaction
								{category.transactionCount === 1 ? "" : "s"}
							</>
						)}

						{canModify(category, user, workspace) && (
							<>
								<button
									type="button"
									onClick={() => setEditing(category)}
								>
									Edit
								</button>

								<button
									type="button"
									onClick={() => handleDelete(category)}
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
