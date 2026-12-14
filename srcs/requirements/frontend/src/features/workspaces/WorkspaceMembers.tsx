import { useState } from "react";
import { useNavigate } from "react-router-dom";
import {
	Alert,
	Badge,
	Button,
	Card,
	EmptyState,
} from "../../components/ui/Primitives";
import { SkeletonList } from "../../components/ui/Skeletons";
import { BRAND_ASSETS } from "../../lib/brand";
import { formatDateTime } from "../../lib/format";
import { useAuth } from "../auth/useAuth";
import { useWorkspace } from "./useWorkspace";
import { useWorkspaceMembers } from "./useWorkspaceMembers";
import type { Workspace } from "./types";

export function WorkspaceMembers({ workspace }: { workspace: Workspace }) {
	const { user } = useAuth();
	const { personalWorkspace, refresh: refreshWorkspaces } = useWorkspace();
	const navigate = useNavigate();
	const { members, isLoading, error, transferOwnership, remove, leave } =
		useWorkspaceMembers(workspace.id);
	const [busy, setBusy] = useState<string | null>(null);

	const isOrganization = workspace.type === "Organization";
	const isOwner = isOrganization && workspace.isOwner;

	const handleTransfer = async (userId: string) => {
		if (!window.confirm("Make this member the new owner? You will become a regular member.")) {
			return;
		}
		const currentOwner = members.find((member) => member.userId === user?.id);
		const newOwner = members.find((member) => member.userId === userId);
		if (!currentOwner || !newOwner) return;
		setBusy(userId);
		const ok = await transferOwnership(
			userId,
			currentOwner.rowVersion,
			newOwner.rowVersion
		);
		setBusy(null);
		// The current user's role changed, so refresh the workspace context too.
		if (ok) await refreshWorkspaces();
	};

	const handleRemove = async (userId: string) => {
		if (!window.confirm("Remove this member from the workspace?")) return;
		const member = members.find((item) => item.userId === userId);
		if (!member) return;
		setBusy(userId);
		await remove(userId, member.rowVersion);
		setBusy(null);
	};

	const handleLeave = async () => {
		if (!window.confirm(`Leave "${workspace.name}"?`)) return;
		const membership = members.find((member) => member.userId === user?.id);
		if (!membership) return;
		setBusy("me");
		const ok = await leave(membership.rowVersion);
		setBusy(null);
		// After leaving, the workspace list no longer contains this workspace.
		if (ok) {
			await refreshWorkspaces();
			navigate(
				personalWorkspace
					? `/workspaces/${personalWorkspace.id}/dashboard`
					: "/",
				{ replace: true }
			);
		}
	};

	return (
		<Card padding="none" className="overflow-hidden">
			<div className="flex flex-wrap items-center justify-between gap-3 border-b border-ink-100 p-5">
				<div>
					<h2 className="text-lg">Members</h2>
					<p className="mt-1 text-sm text-ink-500">
						People who can see and update this workspace.
					</p>
				</div>
				<Badge tone="neutral">{members.length} members</Badge>
			</div>

			{isLoading && <SkeletonList rows={3} />}
			{error && (
				<Alert tone="error" className="m-5">
					{error}
				</Alert>
			)}

			{!isLoading && members.length === 0 && !error && (
				<EmptyState
					title="No members found"
					description="Invite someone from the invitations section below."
					image={BRAND_ASSETS.profile}
					className="m-5"
				/>
			)}

			{members.length > 0 && (
				<ul className="divide-y divide-ink-100">
					{members.map((member) => (
						<li
							key={member.id}
							className="flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:justify-between sm:p-5"
						>
							<div className="flex min-w-0 items-center gap-3">
								<img
									src={BRAND_ASSETS.avatar}
									alt=""
									aria-hidden="true"
									loading="lazy"
									className="h-10 w-10 shrink-0 rounded-full bg-sand-50 object-contain ring-1 ring-ink-100"
								/>
								<div className="min-w-0">
									<p className="flex flex-wrap items-center gap-2 truncate font-semibold text-ink-900">
										<span className="truncate">
											{member.name
												? `${member.name} (${member.email})`
												: member.email}
										</span>
										{member.userId === user?.id && (
											<Badge tone="gold">You</Badge>
										)}
										<Badge tone={member.role === "Owner" ? "info" : "neutral"}>
											{member.role}
										</Badge>
									</p>
									<p className="mt-1 text-xs text-ink-500">
										Joined {formatDateTime(member.joinedAt)}
									</p>
								</div>
							</div>

							{isOwner && member.role === "Member" && (
								<div className="flex flex-wrap gap-2">
									<Button
										type="button"
										variant="secondary"
										size="sm"
										disabled={busy === member.userId}
										onClick={() => handleTransfer(member.userId)}
									>
										Make owner
									</Button>
									<Button
										type="button"
										variant="danger"
										size="sm"
										disabled={busy === member.userId}
										onClick={() => handleRemove(member.userId)}
									>
										Remove
									</Button>
								</div>
							)}
						</li>
					))}
				</ul>
			)}

			{isOrganization && !isOwner && (
				<div className="border-t border-ink-100 p-5">
					<Button
						type="button"
						variant="danger"
						disabled={busy === "me" || !members.some((member) => member.userId === user?.id)}
						onClick={handleLeave}
					>
						Leave workspace
					</Button>
				</div>
			)}
		</Card>
	);
}
