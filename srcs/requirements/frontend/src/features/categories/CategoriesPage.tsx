import { useEffect, useState } from "react";
import { useAuth } from "../auth/AuthContext";
import { useWorkspace } from "../workspaces/WorkspaceContext";
import { CategoryForm } from "./CategoryForm";
import { useCategories } from "./useCategories";
import type { Category, CreateCategoryDto } from "./types";

export function CategoriesPage() {
	const { user } = useAuth();
	const { workspace } = useWorkspace();
	const workspaceId = workspace?.id ?? null;
	const { categories, isLoading, error, create, update, remove } =
		useCategories(workspaceId);
	const [editing, setEditing] = useState<Category | null>(null);

	// Editing state belongs to the old workspace; drop it when switching.
	useEffect(() => {
		setEditing(null);
	}, [workspaceId]);

	if (!workspace) {
		return <p>Select a workspace to manage its categories.</p>;
	}

	const handleUpdate = async (dto: CreateCategoryDto) => {
		if (!editing) return;
		await update(editing.id, { ...dto, rowVersion: editing.rowVersion });
		setEditing(null);
	};

	const handleDelete = async (category: Category) => {
		if (!window.confirm(`Delete category "${category.name}"?`)) return;
		await remove(category.id, category.rowVersion);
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

			<h3>Categories</h3>
			{isLoading && <p>Loading...</p>}
			{error && <p style={{ color: "red" }}>Error: {error}</p>}

			<ul>
				{categories.map((category) => (
					<li key={category.id}>
						{category.name}
						{(workspace.isOwner || category.createdByUserId === user?.id) && (
							<>
								<button type="button" onClick={() => setEditing(category)}>
									Edit
								</button>
								<button type="button" onClick={() => handleDelete(category)}>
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
