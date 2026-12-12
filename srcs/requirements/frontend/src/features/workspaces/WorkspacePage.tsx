import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { getFriendlyErrorMessage } from "../../api/http";
import {
	Alert,
	Badge,
	Button,
	Card,
	PageHeader,
} from "../../components/ui/Primitives";
import { PageSkeleton } from "../../components/ui/Skeletons";
import { BRAND_ASSETS } from "../../lib/brand";
import { formatDateTime } from "../../lib/format";
import { useWorkspace } from "./useWorkspace";
import { useWorkspaces } from "./useWorkspaces";
import { WorkspaceForm } from "./WorkspaceForm";
import { WorkspaceInvitations } from "./WorkspaceInvitations";
import { WorkspaceMembers } from "./WorkspaceMembers";

export function WorkspacePage() {
	const { workspace, personalWorkspace, isLoading, error } = useWorkspace();
	const { update, remove } = useWorkspaces();
	const navigate = useNavigate();
	const [isEditing, setIsEditing] = useState(false);
	const [actionError, setActionError] = useState<string | null>(null);

	const handleUpdate = async ({ name }: { name: string }) => {
		if (!workspace) return;
		setActionError(null);
		await update(workspace.id, { name, rowVersion: workspace.rowVersion });
		setIsEditing(false);
	};

	const handleDelete = async () => {
		if (!workspace) return;
		if (!window.confirm(`Delete "${workspace.name}"? All of its data will be removed.`)) {
			return;
		}
		setActionError(null);
		try {
			await remove(workspace.id, workspace.rowVersion);
			if (personalWorkspace) {
				navigate(`/workspaces/${personalWorkspace.id}/dashboard`, {
				replace: true,
			});
			}
		} catch (e) {
			setActionError(getFriendlyErrorMessage(e));
		}
	};

	if (isLoading && !workspace) return <PageSkeleton showFilters={false} rows={3} />;
	if (error) {
		return (
			<Alert tone="error" title="Could not load workspaces">
				{error}
			</Alert>
		);
	}
	if (!workspace) {
		return (
			<Alert tone="warning" title="No access">
				You don't have access to this workspace.
			</Alert>
		);
	}

	const isOrganization = workspace.type === "Organization";

	return (
		<div className="space-y-6">
			<PageHeader
				title={workspace.name}
				description="Workspace settings, members and invitations."
				actions={
					<>
						<Badge tone={isOrganization ? "info" : "neutral"}>
							{workspace.type}
						</Badge>
						{workspace.isOwner && !isEditing && (
							<Button
								type="button"
								variant="secondary"
								size="sm"
								onClick={() => setIsEditing(true)}
							>
								Edit workspace
							</Button>
						)}
					</>
				}
			/>

			{isEditing && (
				<Card>
					<h2 className="mb-4 text-lg">Edit workspace</h2>
					<WorkspaceForm
						key={workspace.id}
						initialValues={workspace}
						onSubmit={handleUpdate}
						submitLabel="Save changes"
						onCancel={() => setIsEditing(false)}
					/>
				</Card>
			)}

			{actionError && <Alert tone="error">{actionError}</Alert>}

			<Card>
				<div className="flex flex-wrap items-center gap-4">
					<img
						src={workspace.isOwner ? BRAND_ASSETS.hero : BRAND_ASSETS.profile}
						alt=""
						aria-hidden="true"
						loading="lazy"
						className="h-16 w-16 rounded-2xl bg-sand-50 object-contain p-1 ring-1 ring-ink-100"
					/>
					<div className="min-w-0 flex-1">
						<p className="font-display text-lg font-semibold text-ink-900">
							{workspace.name}
						</p>
						<p className="text-sm text-ink-500">
							{workspace.isOwner
								? "You own this workspace and can manage everything in it."
								: "You are a member of this workspace."}
						</p>
					</div>
				</div>

				<dl className="mt-5 grid gap-3 sm:grid-cols-3">
					<div className="rounded-xl bg-sand-50 p-3">
						<dt>Type</dt>
						<dd className="mt-1 text-sm">{workspace.type}</dd>
					</div>
					<div className="rounded-xl bg-sand-50 p-3">
						<dt>Role</dt>
						<dd className="mt-1 text-sm">
							{workspace.isOwner ? "Owner" : "Member"}
						</dd>
					</div>
					<div className="rounded-xl bg-sand-50 p-3">
						<dt>Created</dt>
						<dd className="mt-1 text-sm">{formatDateTime(workspace.createdAt)}</dd>
					</div>
				</dl>
			</Card>

			{isOrganization && (
				<>
					<WorkspaceMembers key={`members-${workspace.id}`} workspace={workspace} />
					<WorkspaceInvitations
						key={`invitations-${workspace.id}`}
						workspace={workspace}
					/>
				</>
			)}

			{workspace.isOwner && isOrganization && (
				<Card className="border-danger-200 bg-danger-50/40">
					<h2 className="text-lg text-danger-700">Danger zone</h2>
					<p className="mt-1 text-sm text-ink-600">
						Deleting the workspace permanently removes its transactions,
						categories, budgets and saving goals.
					</p>
					<Button
						type="button"
						variant="danger"
						className="mt-4"
						onClick={() => void handleDelete()}
					>
						Delete workspace
					</Button>
				</Card>
			)}
		</div>
	);
}
