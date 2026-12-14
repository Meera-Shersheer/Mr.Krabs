import { useState } from "react";
import { Button, Modal, Select } from "../../components/ui/Primitives";
import { Skeleton } from "../../components/ui/Skeletons";
import { useWorkspace } from "./useWorkspace";
import { useWorkspaces } from "./useWorkspaces";
import { WorkspaceForm } from "./WorkspaceForm";
import type { CreateWorkspaceDto } from "./types";

/**
 * Header control that switches the active workspace. It lives in the
 * workspaces feature (not in components/layout) so the layout stays
 * feature-agnostic.
 */
export function WorkspaceSwitcher() {
	const { workspace, workspaces, isLoading, selectWorkspace } = useWorkspace();
	const { create } = useWorkspaces();
	const [isCreating, setIsCreating] = useState(false);

	const handleCreate = async (dto: CreateWorkspaceDto) => {
		await create(dto);
		setIsCreating(false);
	};

	if (isLoading && workspaces.length === 0) {
		return (
			<aside className="border-b border-sand-200 bg-sand-50/70">
				<div
					role="status"
					aria-label="Loading workspaces"
					className="mx-auto flex max-w-7xl items-center gap-3 px-4 py-2.5 sm:px-6 lg:px-8"
				>
					<Skeleton className="h-3 w-16" />
					<Skeleton className="h-9 w-56" />
					<span className="sr-only">Loading workspaces…</span>
				</div>
			</aside>
		);
	}

	return (
		<aside className="border-b border-sand-200 bg-sand-50/70">
			<div className="mx-auto flex max-w-7xl flex-wrap items-center gap-2 px-4 py-2.5 sm:px-6 lg:px-8">
				<label
					htmlFor="workspace-switcher"
					className="sr-only text-xs font-semibold uppercase tracking-wide text-ink-500 sm:not-sr-only"
				>
					Workspace
				</label>
				<Select
					id="workspace-switcher"
					value={workspace?.id ?? ""}
					onChange={(event) => {
						const next = workspaces.find(
							(item) => item.id === Number(event.target.value)
						);
						if (next) selectWorkspace(next);
					}}
					className="w-auto min-w-0 max-w-full flex-1 py-1.5 text-sm sm:max-w-xs sm:flex-none"
				>
					{workspaces.length === 0 && <option value="">No workspaces</option>}
					{workspaces.map((item) => (
						<option key={item.id} value={item.id}>
							{item.name} ({item.type})
						</option>
					))}
				</Select>
				<Button
					variant="secondary"
					size="sm"
					aria-label="New workspace"
					onClick={() => setIsCreating(true)}
				>
					<span className="sm:hidden">New</span>
					<span className="hidden sm:inline">New workspace</span>
				</Button>
			</div>

			<Modal
				open={isCreating}
				title="New workspace"
				onClose={() => setIsCreating(false)}
			>
				<WorkspaceForm
					onSubmit={handleCreate}
					onCancel={() => setIsCreating(false)}
				/>
			</Modal>
		</aside>
	);
}
