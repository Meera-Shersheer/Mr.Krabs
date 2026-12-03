import { Link, Navigate, Route, Routes } from "react-router-dom";
import { AppLayout } from "./components/layout/AppLayout";
import { useAuth } from "./features/auth/AuthContext";
import { Header } from "./features/auth/Header";
import { LoginPage } from "./features/auth/LoginPage";
import { SignUpPage } from "./features/auth/SignUpPage";
import { BudgetsPage } from "./features/budgets/BudgetsPage";
import { CategoriesPage } from "./features/categories/CategoriesPage";
import { NotificationBell } from "./features/notifications/NotificationBell";
import { InvitationsPage } from "./features/notifications/InvitationsPage";
import { NotificationsPage } from "./features/notifications/NotificationsPage";
import { SavingGoalsPage } from "./features/savingGoals/SavingGoalsPage";
import { TransactionsPage } from "./features/transactions/TransactionsPage";
import { WorkspacePage } from "./features/workspaces/WorkspacePage";
import { WorkspaceLayout } from "./features/workspaces/WorkspaceLayout";
import { WorkspaceSwitcher } from "./features/workspaces/WorkspaceSwitcher";
import { useWorkspace } from "./features/workspaces/WorkspaceContext";

function App() {
	const { user } = useAuth();
	const { workspace, personalWorkspace, isLoading, error } = useWorkspace();

	if (!user) {
		return (
			<div>
				<Header />

				<Routes>
					<Route
						path="/signup"
						element={
							<>
								<SignUpPage />
								<p>
									Already have an account? <Link to="/login">Log in</Link>
								</p>
							</>
						}
					/>
					<Route
						path="*"
						element={
							<>
								<LoginPage />
								<p>
									Don't have an account? <Link to="/signup">Sign up</Link>
								</p>
							</>
						}
					/>
				</Routes>
			</div>
		);
	}

	const header = (
		<div>
			<Header />
			<WorkspaceSwitcher />
			<NotificationBell />
		</div>
	);

	const personalWorkspaceRedirect = (path = "") => {
		if (isLoading) return <p>Loading workspace...</p>;
		if (error) return <p role="alert">Could not load workspaces: {error}</p>;
		if (!personalWorkspace) {
			return <p role="alert">Your personal workspace could not be found.</p>;
		}
		return (
			<Navigate
				to={`/workspaces/${personalWorkspace.id}${path}`}
				replace
			/>
		);
	};

	return (
		<Routes>
			<Route element={<AppLayout header={header} workspaceId={workspace?.id} />}>
				<Route path="/workspaces" element={personalWorkspaceRedirect()} />
				<Route path="/notifications" element={<NotificationsPage />} />
				<Route path="/invitations" element={<InvitationsPage />} />
			</Route>
			<Route
				path="/workspaces/:workspaceId"
				element={<WorkspaceLayout header={header} />}
			>
				<Route index element={<WorkspacePage />} />
				<Route path="transactions" element={<TransactionsPage />} />
				<Route path="categories" element={<CategoriesPage />} />
				<Route path="saving-goals" element={<SavingGoalsPage />} />
				<Route path="budgets" element={<BudgetsPage />} />
			</Route>
			<Route path="/" element={personalWorkspaceRedirect()} />
			<Route path="/transactions" element={personalWorkspaceRedirect("/transactions")} />
			<Route path="/categories" element={personalWorkspaceRedirect("/categories")} />
			<Route path="/saving-goals" element={personalWorkspaceRedirect("/saving-goals")} />
			<Route path="/budgets" element={personalWorkspaceRedirect("/budgets")} />
			<Route path="*" element={personalWorkspaceRedirect()} />
		</Routes>
	);
}

export default App;
