import { useState } from "react";
import { Pagination } from "../../components/ui/Pagination";
import {
	Alert,
	Badge,
	Button,
	Card,
	EmptyState,
	PageHeader,
} from "../../components/ui/Primitives";
import { SkeletonList } from "../../components/ui/Skeletons";
import { BRAND_ASSETS } from "../../lib/brand";
import { formatDateTime } from "../../lib/format";
import { usePageClamp, usePaginationState } from "../../lib/usePagination";
import { useWorkspace } from "../workspaces/useWorkspace";
import { useWorkspaceInvitations } from "../workspaces/useWorkspaceInvitations";

export function InvitationsPage() {
	const { refresh: refreshWorkspaces } = useWorkspace();
	const { page, setPage, pageSize, changePageSize } = usePaginationState();
	const {
		received: invitations,
		receivedResult: result,
		isLoading,
		error,
		accept,
		decline,
	} = useWorkspaceInvitations(null, false, true, page, pageSize);
	const [actionId, setActionId] = useState<number | null>(null);

	usePageClamp(result, page, setPage);

	const handleAccept = async (id: number, rowVersion: string) => {
		setActionId(id);
		try {
			if (await accept(id, rowVersion)) await refreshWorkspaces();
		} finally {
			setActionId(null);
		}
	};

	const handleDecline = async (id: number, rowVersion: string) => {
		setActionId(id);
		try {
			await decline(id, rowVersion);
		} finally {
			setActionId(null);
		}
	};

	return (
		<div className="space-y-6">
			<PageHeader
				title="Invitations"
				description="Workspace invitations waiting for your answer."
				actions={
					<Badge tone="gold">
						{result ? `${result.total} total` : "Inbox"}
					</Badge>
				}
			/>

			{error && <Alert tone="error">{error}</Alert>}

			{isLoading ? (
				<SkeletonList rows={3} />
			) : result && invitations.length === 0 ? (
				<EmptyState
					title="No workspace invitations"
					description="When someone invites you to a workspace, it will appear here."
					image={BRAND_ASSETS.claw}
				/>
			) : (
				<ul className="grid gap-4">
					{invitations.map((invitation) => (
						<li key={invitation.id}>
							<Card className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
								<div className="flex min-w-0 items-start gap-3">
									<img
										src={BRAND_ASSETS.dollarFrame}
										alt=""
										aria-hidden="true"
										loading="lazy"
										className="h-12 w-12 shrink-0 rounded-xl object-contain ring-1 ring-ink-100"
									/>
									<div className="min-w-0">
										<p className="flex flex-wrap items-center gap-2 font-semibold text-ink-900">
											<span className="truncate">{invitation.workspaceName}</span>
											<Badge
												tone={
													invitation.status === "Pending" ? "warning" : "neutral"
												}
											>
												{invitation.status}
											</Badge>
										</p>
										<p className="mt-1 text-sm text-ink-500">
											Invited by {invitation.inviterName || "a member"} ·{" "}
											{formatDateTime(invitation.createdAt)}
										</p>
									</div>
								</div>

								{invitation.status === "Pending" && (
									<div className="flex flex-wrap gap-2">
										<Button
											type="button"
											disabled={actionId !== null}
											onClick={() =>
												void handleAccept(invitation.id, invitation.rowVersion)
											}
										>
											{actionId === invitation.id ? "Processing..." : "Accept"}
										</Button>
										<Button
											type="button"
											variant="danger"
											disabled={actionId !== null}
											onClick={() =>
												void handleDecline(invitation.id, invitation.rowVersion)
											}
										>
											Reject
										</Button>
									</div>
								)}
							</Card>
						</li>
					))}
				</ul>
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
