import { useState } from "react";
import { DEFAULT_PAGE_SIZE } from "../../api/pagination";
import { Pagination } from "../../components/ui/Pagination";
import {
	Alert,
	Badge,
	Button,
	Card,
	EmptyState,
	Field,
	Input,
} from "../../components/ui/Primitives";
import { SkeletonList } from "../../components/ui/Skeletons";
import { BRAND_ASSETS } from "../../lib/brand";
import { formatDateTime } from "../../lib/format";
import { usePageClamp, usePaginationState } from "../../lib/usePagination";
import { useWorkspaceInvitations } from "./useWorkspaceInvitations";
import type { Workspace } from "./types";

export function WorkspaceInvitations({ workspace }: { workspace: Workspace }) {
	const canManage = workspace.type === "Organization" && workspace.isOwner;
	const { page, setPage, pageSize, changePageSize } = usePaginationState();
	const { sent, sentResult, isLoading, error, invite, cancel } =
		useWorkspaceInvitations(
			workspace.id,
			canManage,
			false,
			1,
			DEFAULT_PAGE_SIZE,
			page,
			pageSize
		);
	usePageClamp(sentResult, page, setPage);

	const [email, setEmail] = useState("");
	const [isInviting, setIsInviting] = useState(false);
	const [formError, setFormError] = useState<string | null>(null);

	const handleInvite = async (e: React.FormEvent) => {
		e.preventDefault();
		setFormError(null);

		const trimmed = email.trim();
		if (!trimmed) {
			setFormError("Enter the email of a registered user.");
			return;
		}

		setIsInviting(true);
		const ok = await invite(trimmed);
		setIsInviting(false);
		if (ok) setEmail("");
	};

	return (
		<Card padding="none" className="overflow-hidden">
			<div className="flex flex-wrap items-center justify-between gap-3 border-b border-ink-100 p-5">
				<div>
					<h2 className="text-lg">Invitations</h2>
					<p className="mt-1 text-sm text-ink-500">
						Invite registered users to collaborate in this workspace.
					</p>
				</div>
				<Badge tone="neutral">
					{sentResult ? `${sentResult.total} sent` : "Invites"}
				</Badge>
			</div>

			{canManage && (
				<form onSubmit={handleInvite} className="space-y-3 border-b border-ink-100 p-5">
					<Field
						label="Email of a registered user"
						htmlFor="invitee-email"
						hint="They will see the invitation in their Invitations page."
					>
						<Input
							id="invitee-email"
							type="email"
							value={email}
							onChange={(e) => setEmail(e.target.value)}
							placeholder="member@example.com"
						/>
					</Field>

					{formError && <Alert tone="error">{formError}</Alert>}

					<Button type="submit" isLoading={isInviting}>
						{isInviting ? "Sending..." : "Send invitation"}
					</Button>
				</form>
			)}

			{isLoading && <SkeletonList rows={3} />}
			{error && (
				<Alert tone="error" className="m-5">
					{error}
				</Alert>
			)}

			{!isLoading && canManage && sentResult && sent.length === 0 && !error && (
				<EmptyState
					title="No invitations sent"
					description="Send your first invitation above."
					image={BRAND_ASSETS.clawSmall}
					className="m-5"
				/>
			)}

			{sent.length > 0 && (
				<ul className="divide-y divide-ink-100">
					{sent.map((invitation) => (
						<li
							key={invitation.id}
							className="flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:justify-between sm:p-5"
						>
							<div className="min-w-0">
								<p className="flex flex-wrap items-center gap-2 font-semibold text-ink-900">
									<span className="truncate">{invitation.inviteeEmail}</span>
									<Badge
										tone={invitation.status === "Pending" ? "warning" : "neutral"}
									>
										{invitation.status}
									</Badge>
								</p>
								<p className="mt-1 text-xs text-ink-500">
									Sent {formatDateTime(invitation.createdAt)}
								</p>
							</div>

							{invitation.status === "Pending" && (
								<Button
									type="button"
									variant="danger"
									size="sm"
									onClick={() => cancel(invitation.id, invitation.rowVersion)}
								>
									Cancel
								</Button>
							)}
						</li>
					))}
				</ul>
			)}

			{sentResult && (
				<div className="px-5 pb-5">
					<Pagination
						page={page}
						pageSize={pageSize}
						total={sentResult.total}
						totalPages={sentResult.totalPages}
						onPageChange={setPage}
						onPageSizeChange={changePageSize}
						disabled={isLoading}
					/>
				</div>
			)}
		</Card>
	);
}
