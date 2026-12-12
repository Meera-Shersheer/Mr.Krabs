import type { ReactNode } from "react";
import { Link, Navigate, Outlet, useParams } from "react-router-dom";
import { AppLayout } from "../../components/layout/AppLayout";
import { Alert, Button, Card } from "../../components/ui/Primitives";
import { PageSkeleton } from "../../components/ui/Skeletons";
import { useWorkspace } from "./useWorkspace";

interface Props {
	header: ReactNode;
}

export function WorkspaceLayout({ header }: Props) {
	const { workspaceId } = useParams();
	const id = Number(workspaceId);

	if (!Number.isInteger(id) || id <= 0) {
		return <Navigate to="/" replace />;
	}

	return <WorkspaceRouteContent key={id} id={id} header={header} />;
}

function WorkspaceRouteContent({ id, header }: Props & { id: number }) {
	const {
		workspace,
		personalWorkspace,
		isLoading,
		error,
		refresh,
	} = useWorkspace();

	let content: ReactNode;
	if (isLoading && !workspace) {
		content = <PageSkeleton showFilters={false} rows={4} />;
	} else if (error) {
		content = (
			<Alert tone="error" title="Could not load workspaces">
				<p>{error}</p>
				<Button
					type="button"
					variant="secondary"
					size="sm"
					className="mt-3"
					onClick={() => void refresh()}
				>
					Retry
				</Button>
			</Alert>
		);
	} else if (!workspace) {
		content = (
			<Card className="mx-auto max-w-lg text-center">
				<h2 className="text-lg">You don't have access to this workspace</h2>
				<p className="mt-2 text-sm text-ink-500">
					It may have been deleted, or you may have left it.
				</p>
				<Link
					to={
						personalWorkspace
							? `/workspaces/${personalWorkspace.id}/dashboard`
							: "/"
					}
					className="mt-4 inline-block"
				>
					Go to your personal workspace
				</Link>
			</Card>
		);
	} else {
		content = <Outlet key={id} />;
	}

	return (
		<AppLayout header={header} workspaceId={id}>
			{content}
		</AppLayout>
	);
}
