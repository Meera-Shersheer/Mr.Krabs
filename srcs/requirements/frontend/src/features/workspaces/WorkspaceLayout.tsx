import { useEffect, useState } from "react";
import type { ReactNode } from "react";
import { Link, Navigate, Outlet, useParams } from "react-router-dom";
import { AppLayout } from "../../components/layout/AppLayout";
import { useWorkspace } from "./WorkspaceContext";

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
	const [accessDenied, setAccessDenied] = useState(false);

	useEffect(() => {
		const handleAccessError = (event: Event) => {
			const detail = (event as CustomEvent<{ workspaceId: number }>).detail;
			if (detail?.workspaceId === id) setAccessDenied(true);
		};
		window.addEventListener("workspace:access-error", handleAccessError);
		return () => {
			window.removeEventListener("workspace:access-error", handleAccessError);
		};
	}, [id]);

	let content: ReactNode;
	if (isLoading && !workspace) {
		content = <p>Loading workspace...</p>;
	} else if (error) {
		content = (
			<div role="alert">
				<p>Could not load workspaces: {error}</p>
				<button type="button" onClick={() => void refresh()}>
					Retry
				</button>
			</div>
		);
	} else if (!workspace || accessDenied) {
		content = (
			<div role="alert">
				<p>You don't have access to this workspace.</p>
				<Link
					to={
						personalWorkspace
							? `/workspaces/${personalWorkspace.id}/transactions`
							: "/"
					}
				>
					Go to your personal workspace
				</Link>
			</div>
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
