
import { useCallback, useEffect, useRef, useState } from "react";
import {
	Alert,
	Badge,
	Button,
	Card,
	EmptyState,
	Modal,
	PageHeader,
	Spinner,
} from "../../../components/ui/Primitives";
import { getFriendlyErrorMessage } from "../../../api/http";
import { useAuth } from "../../auth/useAuth";
import { useRealtimeRefresh } from "../../realtime/useRealtimeRefresh";
import { adminComplianceService } from "./adminComplianceService";
import type {
	ComplianceDecision,
	ComplianceRequest,
	ComplianceStatus,
} from "./types";

type StatusFilter = "all" | ComplianceStatus;

interface PendingDecision {
	request: ComplianceRequest;
	decision: ComplianceDecision;
}

const PAGE_SIZE = 50;

const STATUS_FILTERS: { value: StatusFilter; label: string }[] = [
	{ value: "all", label: "All requests" },
	{ value: "pending", label: "Pending" },
	{ value: "approved", label: "Approved" },
	{ value: "rejected", label: "Rejected" },
	{ value: "revoked", label: "Revoked" },
];

const statusTone = (
	status: ComplianceStatus
): "success" | "danger" | "warning" | "neutral" => {
	switch (status) {
		case "approved":
			return "success";
		case "rejected":
		case "revoked":
			return "danger";
		case "pending":
			return "warning";
		default:
			return "neutral";
	}
};

const purposeLabel = (request: ComplianceRequest) => {
	switch (request.purpose) {
		case "personal":
			return "Personal data export";
		case "financial":
			return "Financial data export";
		case "deletion":
			return "Account deletion";
	}
};

const formatDate = (value: string | null) =>
	value ? new Date(value).toLocaleString() : "—";

const isExpired = (request: ComplianceRequest) =>
	request.expiresAt !== null &&
	new Date(request.expiresAt).getTime() <= Date.now();

const canRevoke = (request: ComplianceRequest) => {
    if (
        request.status !== "approved" ||
        request.downloadedAt !== null ||
        request.expiresAt === null
    ) {
        return false;
    }

    const expiresAt = new Date(request.expiresAt).getTime();

    return Number.isFinite(expiresAt) && expiresAt > Date.now();
};

const decisionDescription = (decision: ComplianceDecision) => {
	switch (decision) {
		case "approve":
			return "Approving makes the requested export available to the user for one download within 24 hours.";
		case "reject":
			return "Rejecting closes this request. The user will not be able to download the requested data.";
		case "revoke":
			return "Revoking cancels the approval before the user downloads the export.";
	}
};

const decisionTitle = (decision: ComplianceDecision) => {
	switch (decision) {
		case "approve":
			return "Approve request?";
		case "reject":
			return "Reject request?";
		case "revoke":
			return "Revoke approval?";
	}
};

export function CompliancePage() {
	const { user } = useAuth();
	const [requests, setRequests] = useState<ComplianceRequest[]>([]);
	const [statusFilter, setStatusFilter] = useState<StatusFilter>("all");
	const [page, setPage] = useState(1);
	const [hasNextPage, setHasNextPage] = useState(false);
	const [isLoading, setIsLoading] = useState(true);
	const [busyId, setBusyId] = useState<string | null>(null);
	const [pendingDecision, setPendingDecision] =
		useState<PendingDecision | null>(null);
	const [error, setError] = useState<string | null>(null);
	const [success, setSuccess] = useState<string | null>(null);

	
const requestSequence = useRef(0);

const refreshRequests = useCallback(async (showLoading = false) => {
    const requestId = ++requestSequence.current;

    if (showLoading) {
        setIsLoading(true);
    }

    try {
        const data = await adminComplianceService.getRequests(
            page,
            statusFilter === "all" ? undefined : statusFilter,
        );

        if (requestId !== requestSequence.current) return;

		setRequests(data.items);
		setHasNextPage(data.hasNextPage);
        setError(null);
    } catch (requestError) {
        if (requestId === requestSequence.current) {
            setError(getFriendlyErrorMessage(requestError));
        }
    } finally {
        if (requestId === requestSequence.current) {
            setIsLoading(false);
        }
    }
}, [page, statusFilter]);

useEffect(() => {
    const requestId = ++requestSequence.current;
    let cancelled = false;

    const loadRequests = async () => {
        try {
            const data = await adminComplianceService.getRequests(
                page,
                statusFilter === "all" ? undefined : statusFilter,
            );

            if (!cancelled && requestId === requestSequence.current) {
				setRequests(data.items);
				setHasNextPage(data.hasNextPage);
                setError(null);
            }
        } catch (requestError) {
            if (!cancelled && requestId === requestSequence.current) {
                setError(getFriendlyErrorMessage(requestError));
            }
        } finally {
            if (!cancelled && requestId === requestSequence.current) {
                setIsLoading(false);
            }
        }
    };

    void loadRequests();

    return () => {
        cancelled = true;
    };
}, [page, statusFilter]);


useRealtimeRefresh(
    ["ComplianceQueueChanged"],
    () => refreshRequests()
);

const changeFilter = (filter: StatusFilter) => {
    if (filter === statusFilter && page === 1) return;

    setIsLoading(true);
    setStatusFilter(filter);
    setPage(1);
    setSuccess(null);
};

	const openDecision = (
		request: ComplianceRequest,
		decision: ComplianceDecision
	) => {
		setError(null);
		setSuccess(null);
		setPendingDecision({ request, decision });
	};

	const closeDecision = useCallback(() => {
		if (busyId !== null) return;
		setPendingDecision(null);
	}, [busyId]);

	const confirmDecision = async () => {
		if (!pendingDecision) return;

		const { request, decision } = pendingDecision;

		setBusyId(request.id);
		setError(null);
		setSuccess(null);

		try {
			const result = await adminComplianceService.decide(
				request.id,
				decision
			);

			if (decision === "approve") {
				setSuccess(
					result.confirmationEmail === "sent"
						? "Request approved. The user was sent a confirmation email."
						: "Request approved. The confirmation email could not be sent."
				);
			} else if (decision === "reject") {
				setSuccess("Request rejected successfully.");
			} else {
				setSuccess("Approval revoked successfully.");
			}

			setPendingDecision(null);
			await refreshRequests();
		} catch (decisionError) {
			setError(getFriendlyErrorMessage(decisionError));
		} finally {
			setBusyId(null);
		}
	};

	return (
		<div className="space-y-6">
			<PageHeader
				title="GDPR Compliance"
				//description="Review and manage user data export and account deletion requests."
				actions={
					<Button
						variant="secondary"
						onClick={() => void refreshRequests(true)}
						isLoading={isLoading}
					>
						Refresh queue
					</Button>
				}
			/>

			<Alert tone="info">
				Account deletion approval does not immediately delete an account.
				It gives the user 24 hours to sign in, confirm their current password,
				and complete the deletion themselves.
			</Alert>

			{error && <Alert tone="error">{error}</Alert>}
			{success && <Alert tone="success">{success}</Alert>}

			<Card padding="sm">
				<div className="flex flex-wrap items-center gap-2">
					{STATUS_FILTERS.map((filter) => (
						<Button
							key={filter.value}
							size="sm"
							variant={
								statusFilter === filter.value ? "primary" : "secondary"
							}
							onClick={() => changeFilter(filter.value)}
							disabled={isLoading}
						>
							{filter.label}
						</Button>
					))}
				</div>
			</Card>

			<div className="flex items-center justify-between gap-3">
				<div>
					<h2 className="text-lg">Requests</h2>
					<p className="text-sm text-ink-500">
						Page {page} · Maximum {PAGE_SIZE} requests per page
					</p>
				</div>
				<Badge tone="info">{requests.length} shown</Badge>
			</div>

			{isLoading ? (
				<Card className="flex items-center justify-center gap-3 py-12">
					<Spinner className="h-5 w-5" />
					<p className="text-sm text-ink-500">Loading compliance requests...</p>
				</Card>
			) : requests.length === 0 ? (
				<EmptyState
					title="No requests found"
					description="There are no compliance requests matching this filter."
				/>
			) : (
				<div className="space-y-4">
					{requests.map((request) => {
						const isOwnRequest =
							request.requesterId !== null &&
							request.requesterId === user?.id;

						return (
							<Card key={request.id} className="space-y-4">
								<div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-start">
									<div className="min-w-0">
										<div className="flex flex-wrap items-center gap-2">
											<h3 className="font-semibold text-ink-900">
												{purposeLabel(request)}
											</h3>
											<Badge tone={statusTone(request.status)}>
												{request.status}
											</Badge>
										</div>
										<p className="mt-1 break-all text-xs text-ink-500">
											Request ID: {request.id}
										</p>
									</div>

									{request.purpose === "financial" && (
										<Badge tone="info">
											{request.format.toUpperCase()}
										</Badge>
									)}
								</div>

								<div className="grid gap-4 rounded-xl bg-sand-50 p-4 text-sm sm:grid-cols-2 lg:grid-cols-3">
									<div>
										<p className="text-xs font-semibold uppercase text-ink-500">
											Requester ID
										</p>
										<p className="mt-1 break-all font-medium">
											{request.requesterId ?? "Unavailable"}
										</p>
									</div>

									<div>
										<p className="text-xs font-semibold uppercase text-ink-500">
											Submitted
										</p>
										<p className="mt-1">{formatDate(request.submittedAt)}</p>
									</div>

									<div>
										<p className="text-xs font-semibold uppercase text-ink-500">
											Decision date
										</p>
										<p className="mt-1">{formatDate(request.decidedAt)}</p>
									</div>

									<div>
										<p className="text-xs font-semibold uppercase text-ink-500">
											Approval expiry
										</p>
										<p className="mt-1">{formatDate(request.expiresAt)}</p>
									</div>

									<div>
										<p className="text-xs font-semibold uppercase text-ink-500">
											Download status
										</p>
										<p className="mt-1">
											{request.downloadedAt
												? `Downloaded ${formatDate(request.downloadedAt)}`
												: request.status === "approved" && isExpired(request)
													? "Approval expired"
													: "Not downloaded"}
										</p>
									</div>

									{request.workspaceId !== null && (
										<div>
											<p className="text-xs font-semibold uppercase text-ink-500">
												Workspace ID
											</p>
											<p className="mt-1">{request.workspaceId}</p>
										</div>
									)}

									{request.startDate && (
										<div>
											<p className="text-xs font-semibold uppercase text-ink-500">
												Export start date
											</p>
											<p className="mt-1">{formatDate(request.startDate)}</p>
										</div>
									)}

									{request.endDate && (
										<div>
											<p className="text-xs font-semibold uppercase text-ink-500">
												Export end date
											</p>
											<p className="mt-1">{formatDate(request.endDate)}</p>
										</div>
									)}

									{request.categoryId !== null && (
										<div>
											<p className="text-xs font-semibold uppercase text-ink-500">
												Category ID
											</p>
											<p className="mt-1">{request.categoryId}</p>
										</div>
									)}
								</div>

								{isOwnRequest && (request.status === "pending" ||
    								    (request.status === "approved" && canRevoke(request))) && (
    								    <Alert tone="warning">
    								        You cannot approve, reject, or revoke your own request.
    								    </Alert>
    								)}

								<div className="flex flex-wrap justify-end gap-2 border-t border-ink-100 pt-4">
									{request.status === "pending" && (
										<>
											<Button
												size="sm"
												variant="danger"
												disabled={isOwnRequest || busyId !== null}
												onClick={() => openDecision(request, "reject")}
											>
												Reject
											</Button>
											<Button
												size="sm"
												disabled={isOwnRequest || busyId !== null}
												onClick={() => openDecision(request, "approve")}
											>
												Approve
											</Button>
										</>
									)}

									{request.status === "approved" && (
										<Button
											size="sm"
											variant="danger"
											disabled={isOwnRequest || !canRevoke(request) || busyId !== null}											onClick={() => openDecision(request, "revoke")}
										>
											Revoke approval
										</Button>
									)}
								</div>
							</Card>
						);
					})}
				</div>
			)}

			<div className="flex items-center justify-between gap-3">
				<Button
					variant="secondary"
					size="sm"
					disabled={page === 1 || isLoading}
					onClick={() => {
					    setIsLoading(true);
					    setPage((current) => Math.max(1, current - 1));
					}}
				>
					Previous
				</Button>

				<span className="text-sm text-ink-500">Page {page}</span>

				<Button
					variant="secondary"
					size="sm"
					disabled={!hasNextPage || isLoading}
					onClick={() => {
					    setIsLoading(true);
					    setPage((current) => current + 1);
					}}
				>
					Next
				</Button>
			</div>

			<Modal
				open={pendingDecision !== null}
				title={
					pendingDecision
						? decisionTitle(pendingDecision.decision)
						: "Confirm decision"
				}
				onClose={closeDecision}
			>
				{pendingDecision && (
					<div className="space-y-4">
						<p className="text-sm text-ink-600">
							{decisionDescription(pendingDecision.decision)}
						</p>

						<div className="rounded-xl bg-sand-50 p-3 text-sm">
							<p className="font-semibold">
								{purposeLabel(pendingDecision.request)}
							</p>
							<p className="mt-1 break-all text-xs text-ink-500">
								{pendingDecision.request.id}
							</p>
						</div>

						{pendingDecision.decision === "approve" &&
							pendingDecision.request.purpose === "deletion" && (
								<Alert tone="warning">
									This approval only authorizes the user to complete
									account deletion within 24 hours. It does not delete
									the account on your behalf.
								</Alert>
							)}

						<div className="flex justify-end gap-2">
							<Button
								variant="secondary"
								disabled={busyId !== null}
								onClick={closeDecision}
							>
								Cancel
							</Button>
							<Button
								variant={
									pendingDecision.decision === "approve"
										? "primary"
										: "danger"
								}
								isLoading={busyId === pendingDecision.request.id}
								disabled={busyId !== null}
								onClick={() => void confirmDecision()}
							>
								Confirm
							</Button>
						</div>
					</div>
				)}
			</Modal>
		</div>
	);
}
