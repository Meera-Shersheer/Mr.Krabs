
import { useCallback, useEffect, useRef, useState } from "react";
import type { FormEvent } from "react";
import { useNavigate } from "react-router-dom";
import { getFriendlyErrorMessage } from "../../api/http";
import {
	Alert,
	Badge,
	Button,
	Card,
	EmptyState,
	Field,
	Input,
	Modal,
	PageHeader,
} from "../../components/ui/Primitives";
import { SkeletonList } from "../../components/ui/Skeletons";
import { BRAND_ASSETS } from "../../lib/brand";
import { useAuth } from "../auth/useAuth";
import { gdprService } from "./gdprService";
import type { ExportFormat, GdprPurpose, GdprRequest } from "./types";
import { useRealtimeRefresh } from "../realtime/useRealtimeRefresh";

type RequestAction = "personal" | "financial-json" | "financial-csv" | "deletion";

const isActiveApproval = (request: GdprRequest) =>
	request.status === "approved" &&
	request.expiresAt !== null &&
	new Date(request.expiresAt).getTime() > Date.now();

const formatDate = (value: string | null) =>
	value ? new Date(value).toLocaleString() : "—";

const requestTitle = (request: GdprRequest) => {
	if (request.purpose === "deletion") return "Account deletion";
	if (request.purpose === "personal") return "Personal data report";
	return `Financial export (${request.format.toUpperCase()})`;
};

const statusTone = (
	status: string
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

export function GdprPage() {
	const { user, logout } = useAuth();
	const navigate = useNavigate();
	const [requests, setRequests] = useState<GdprRequest[]>([]);
	const [isLoading, setIsLoading] = useState(true);
	const [action, setAction] = useState<RequestAction | null>(null);
	const [downloadingId, setDownloadingId] = useState<string | null>(null);
	const [error, setError] = useState<string | null>(null);
	const [success, setSuccess] = useState<string | null>(null);
	const [deletionRequest, setDeletionRequest] = useState<GdprRequest | null>(null);
	const [deletionPassword, setDeletionPassword] = useState("");
	const [deletionConfirmed, setDeletionConfirmed] = useState(false);
	const [deletionError, setDeletionError] = useState<string | null>(null);
	const [isDeleting, setIsDeleting] = useState(false);

	const requestSequence = useRef(0);

const refreshRequests = useCallback(async (showLoading = false) => {
    const requestId = ++requestSequence.current;

    if (showLoading) {
        setIsLoading(true);
    }

    try {
        const data = await gdprService.listRequests();

        if (requestId !== requestSequence.current) return;

        setRequests(data);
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
}, []);

useEffect(() => {
    const requestId = ++requestSequence.current;
    let cancelled = false;

    const loadRequests = async () => {
        try {
            const data = await gdprService.listRequests();

            if (!cancelled && requestId === requestSequence.current) {
                setRequests(data);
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
}, []);

	useRealtimeRefresh(
	    ["ExportRequestsChanged"],
	    () => refreshRequests(false),
	);

	const isAdmin = user?.roles.includes("Admin") ?? false;
	const busy = action !== null || downloadingId !== null;
	const hasPending = (purpose: GdprPurpose, format?: string) =>
		requests.some(
			(request) =>
				request.purpose === purpose &&
				request.status === "pending" &&
				(format === undefined || request.format === format)
		);
	const hasOpenDeletionRequest = requests.some(
		(request) =>
			request.purpose === "deletion" &&
			(request.status === "pending" || isActiveApproval(request))
	);

	const submitExport = async (
		purpose: Extract<GdprPurpose, "personal" | "financial">,
		format: ExportFormat,
		actionName: Extract<RequestAction, "personal" | "financial-json" | "financial-csv">
	) => {
		setAction(actionName);
		setError(null);
		setSuccess(null);
		try {
			await gdprService.requestExport(purpose, format);
			setSuccess("Your export request was submitted for review.");
			await refreshRequests(false);
		} catch (requestError) {
			setError(getFriendlyErrorMessage(requestError));
		} finally {
			setAction(null);
		}
	};

	const submitDeletionRequest = async () => {
		setAction("deletion");
		setError(null);
		setSuccess(null);
		try {
			await gdprService.requestAccountDeletion();
			setSuccess("Your account deletion request was submitted for review.");
			await refreshRequests(false);
		} catch (requestError) {
			setError(getFriendlyErrorMessage(requestError));
		} finally {
			setAction(null);
		}
	};

	const downloadRequest = async (request: GdprRequest) => {
		setDownloadingId(request.id);
		setError(null);
		setSuccess(null);
		try {
			const { blob, filename } = await gdprService.download(request);
			const url = URL.createObjectURL(blob);
			const anchor = document.createElement("a");
			anchor.href = url;
			anchor.download =
				filename ??
				(request.purpose === "personal"
					? "my-personal-data.json"
					: `my-financial-data.${request.format}`);
			document.body.appendChild(anchor);
			anchor.click();
			anchor.remove();
			window.setTimeout(() => URL.revokeObjectURL(url), 0);
			setSuccess("Your approved export has been downloaded.");
			await refreshRequests(false);
		} catch (requestError) {
			setError(getFriendlyErrorMessage(requestError));
		} finally {
			setDownloadingId(null);
		}
	};

	const closeDeletionModal = () => {
		if (isDeleting) return;
		setDeletionRequest(null);
		setDeletionPassword("");
		setDeletionConfirmed(false);
		setDeletionError(null);
	};

	const confirmAccountDeletion = async (event: FormEvent<HTMLFormElement>) => {
		event.preventDefault();
		if (!deletionRequest || !deletionConfirmed || !deletionPassword) return;

		setIsDeleting(true);
		setDeletionError(null);
		try {
			await gdprService.deleteAccount(deletionRequest.id, deletionPassword);
			await logout();
			navigate("/login", {
				replace: true,
				state: { accountDeleted: true },
			});
		} catch (requestError) {
			setDeletionError(getFriendlyErrorMessage(requestError));
			setIsDeleting(false);
		}
	};

	return (
		<div className="space-y-6">
			<PageHeader
				title="Privacy & GDPR"
				description="Request copies of your data, download approved exports, or request account deletion."
			/>

			{error && <Alert tone="error">{error}</Alert>}
			{success && <Alert tone="success">{success}</Alert>}
			{isAdmin && (
				<Alert tone="info">
					Financial exports and personal-data reports are unavailable to administrator
					accounts. Account deletion requests remain available.
				</Alert>
			)}

			<div className="grid gap-4 lg:grid-cols-2">
				<Card>
					<h2 className="text-xl">Export your data</h2>
					<p className="mt-2 text-sm text-ink-500">
						Requests are reviewed before a one-time download becomes available.
						Approved downloads expire after 24 hours.
					</p>
					<div className="mt-5 space-y-3">
						<div>
							<h3 className="text-base">Personal data report</h3>
							<p className="mt-1 text-sm text-ink-500">
								A JSON report of account, workspace, notification, request, and
								available personal financial data.
							</p>
							<Button
								className="mt-3"
								disabled={busy || isLoading || isAdmin || hasPending("personal")}
								isLoading={action === "personal"}
								onClick={() => void submitExport("personal", "json", "personal")}
							>
								{hasPending("personal")
									? "Personal report request pending"
									: "Request personal data report"}
							</Button>
						</div>
						<div className="border-t border-ink-100 pt-4">
							<h3 className="text-base">Financial data export</h3>
							<p className="mt-1 text-sm text-ink-500">
								Exports cover your exclusively owned personal workspace.
							</p>
							<div className="mt-3 flex flex-wrap gap-2">
								{(["json", "csv"] as const).map((format) => (
									<Button
										key={format}
										variant="secondary"
										disabled={
											busy ||
											isLoading ||
											isAdmin ||
											hasPending("financial", format)
										}
										isLoading={action === `financial-${format}`}
										onClick={() =>
											void submitExport(
												"financial",
												format,
												`financial-${format}`
											)
										}
									>
										{hasPending("financial", format)
											? `${format.toUpperCase()} request pending`
											: `Request ${format.toUpperCase()} export`}
									</Button>
								))}
							</div>
						</div>
					</div>
				</Card>

				<Card>
					<h2 className="text-xl">Delete your account</h2>
					<p className="mt-2 text-sm text-ink-500">
						Account deletion requires a reviewed request, approval, and current
						password confirmation. Organization ownership and shared records may
						need to be resolved before deletion can proceed.
					</p>
					<Button
						variant="danger"
						className="mt-5"
						disabled={busy || isLoading || hasOpenDeletionRequest}
						isLoading={action === "deletion"}
						onClick={() => void submitDeletionRequest()}
					>
						{hasPending("deletion")
							? "Deletion request pending"
							: hasOpenDeletionRequest
								? "Deletion approval available below"
								: "Request account deletion"}
					</Button>
				</Card>
			</div>

			<section className="space-y-3">
				<div>
					<h2 className="text-xl">Your privacy requests</h2>
					<p className="mt-1 text-sm text-ink-500">
						Requests are shown newest first. Downloads are available only once
						while approval is active.
					</p>
				</div>

				{isLoading ? (
					<SkeletonList rows={3} />
				) : requests.length === 0 ? (
					<EmptyState
						title="No privacy requests yet"
						description="Your export and account deletion requests will appear here."
						image={BRAND_ASSETS.security}
					/>
				) : (
					<div className="space-y-3">
						{requests.map((request) => (
							<Card key={request.id} padding="md">
								<div className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
									<div className="min-w-0">
										<div className="flex flex-wrap items-center gap-2">
											<h3 className="text-base">{requestTitle(request)}</h3>
											<Badge tone={statusTone(request.status)}>
												{request.status}
											</Badge>
										</div>
										<dl className="mt-3 grid gap-x-6 gap-y-2 text-sm sm:grid-cols-2">
											<div>
												<dt>Submitted</dt>
												<dd>{formatDate(request.submittedAt)}</dd>
											</div>
											{request.decidedAt && (
												<div>
													<dt>Reviewed</dt>
													<dd>{formatDate(request.decidedAt)}</dd>
												</div>
											)}
											{request.expiresAt && (
												<div>
													<dt>Approval expires</dt>
													<dd>{formatDate(request.expiresAt)}</dd>
												</div>
											)}
											{request.downloadedAt && (
												<div>
													<dt>Downloaded</dt>
													<dd>{formatDate(request.downloadedAt)}</dd>
												</div>
											)}
										</dl>
									</div>

									<div className="flex shrink-0 flex-wrap gap-2">
										{request.purpose !== "deletion" &&
											request.status === "approved" &&
											!request.downloadedAt &&
											(isActiveApproval(request) ? (
												<Button
													size="sm"
													disabled={busy}
													isLoading={downloadingId === request.id}
													onClick={() => void downloadRequest(request)}
												>
													Download
												</Button>
											) : (
												<Badge tone="neutral">Approval expired</Badge>
											))}
										{request.purpose === "deletion" &&
											isActiveApproval(request) && (
												<Button
													size="sm"
													variant="danger"
													disabled={busy}
													onClick={() => {
														setDeletionError(null);
														setDeletionRequest(request);
													}}
												>
													Confirm deletion
												</Button>
											)}
									</div>
								</div>
							</Card>
						))}
					</div>
				)}
			</section>

			<Modal
				open={deletionRequest !== null}
				title="Permanently delete your account?"
				onClose={closeDeletionModal}
			>
				<form onSubmit={confirmAccountDeletion} className="space-y-4">
					<Alert tone="warning">
						This permanently deletes your account and personal data. This action
						cannot be undone.
					</Alert>
					<Field
						label="Current password"
						htmlFor="deletion-password"
						hint="Enter the password for your account to confirm."
						required
					>
						<Input
							id="deletion-password"
							type="password"
							autoComplete="current-password"
							value={deletionPassword}
							onChange={(event) => setDeletionPassword(event.target.value)}
							required
						/>
					</Field>
					<label className="flex items-start gap-3 text-sm text-ink-700">
						<input
							type="checkbox"
							checked={deletionConfirmed}
							onChange={(event) => setDeletionConfirmed(event.target.checked)}
							className="mt-1"
						/>
						<span>I understand that account deletion is permanent.</span>
					</label>
					{deletionError && <Alert tone="error">{deletionError}</Alert>}
					<div className="flex flex-wrap justify-end gap-2">
						<Button
							type="button"
							variant="secondary"
							disabled={isDeleting}
							onClick={closeDeletionModal}
						>
							Cancel
						</Button>
						<Button
							type="submit"
							variant="danger"
							isLoading={isDeleting}
							disabled={!deletionConfirmed || !deletionPassword.trim()}
						>
							Delete account
						</Button>
					</div>
				</form>
			</Modal>
		</div>
	);
}
