
import { Link, Navigate, Outlet, Route, Routes } from "react-router-dom";
import { useAuth } from "./features/auth/useAuth";
import { AppLayout } from "./components/layout/AppLayout";
import { Header } from "./features/auth/Header";
import { LoginPage } from "./features/auth/LoginPage";
import { SignUpPage } from "./features/auth/SignUpPage";
import { BudgetsPage } from "./features/budgets/BudgetsPage";
import { CategoriesPage } from "./features/categories/CategoriesPage";
import { DashboardPage } from "./features/dashboard/DashboardPage";
import { NotificationBell } from "./features/notifications/NotificationBell";
import { InvitationsPage } from "./features/notifications/InvitationsPage";
import { NotificationsPage } from "./features/notifications/NotificationsPage";
import { SavingGoalsPage } from "./features/savingGoals/SavingGoalsPage";
import { TransactionsPage } from "./features/transactions/TransactionsPage";
import { WorkspacePage } from "./features/workspaces/WorkspacePage";
import { WorkspaceLayout } from "./features/workspaces/WorkspaceLayout";
import { WorkspaceSwitcher } from "./features/workspaces/WorkspaceSwitcher";
import { useWorkspace } from "./features/workspaces/useWorkspace";
import { ConfirmEmailPage } from "./features/auth/ConfirmEmailPage";
import { ForgotPasswordPage } from "./features/auth/ForgotPasswordPage";
import { ResetPasswordPage } from "./features/auth/ResetPasswordPage";
import { GoogleCallbackPage } from "./features/auth/GoogleCallbackPage";
import { TwoFactorSetupPage } from "./features/auth/TwoFactorSetupPage";

function GuestRoute() {
  const { user, isInitializing } = useAuth();

  if (isInitializing) {
    return <div>Loading...</div>;
  }

  return user ? <Navigate to="/transactions" replace /> : <Outlet />;
}

function ProtectedRoute() {
  const { user, isInitializing } = useAuth();

  if (isInitializing) {
    return <div>Loading...</div>;
  }

  return user ? <Outlet /> : <Navigate to="/login" replace />;
}

function EnrollmentRoute() {
  const { enrollmentToken } = useAuth();

  return enrollmentToken ? <TwoFactorSetupPage /> : <Navigate to="/login" replace />;
}

function App() {
	const { user } = useAuth();
	const { activeWorkspaceId, personalWorkspace, isLoading, error } = useWorkspace();

	if (!user) {
	    return (
	        <div>
	            <Header />
					<Routes>
					    <Route
					        path="/auth/google/callback"
					        element={<GoogleCallbackPage />}
					    />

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

	const activeWorkspaceRedirect = (path = "/dashboard") => {
		if (isLoading) return <p>Loading workspace...</p>;
		if (error) return <p role="alert">Could not load workspaces: {error}</p>;
		const targetWorkspaceId = activeWorkspaceId ?? personalWorkspace?.id;
		if (!targetWorkspaceId) {
			return <p role="alert">Your personal workspace could not be found.</p>;
		}
		return (
			<Navigate
				to={`/workspaces/${targetWorkspaceId}${path}`}
				replace
			/>
		);
	};

	return (
		<Routes>
			<Route element={<AppLayout />}>
				<Route path="/confirm-email" element={<ConfirmEmailPage />} />
				<Route path="/two-factor-setup" element={<EnrollmentRoute />}/>

				<Route element={<GuestRoute />}>
				<Route path="/login" element={<LoginPage />} />
				<Route path="/signup" element={<SignUpPage />} />
				<Route path="/forgot-password" element={<ForgotPasswordPage />} />
				<Route path="/reset-password" element={<ResetPasswordPage />} />
				</Route>

				<Route element={<ProtectedRoute />}>
				</Route>

				<Route path="/" element={<Navigate to="/transactions" replace />} />
				<Route path="*" element={<Navigate to="/" replace />} />
			</Route>
			<Route path="/auth/google/callback" element={<GoogleCallbackPage />}/>

			<Route element={<AppLayout header={header} workspaceId={activeWorkspaceId ?? undefined} />}>
				<Route path="/workspaces" element={activeWorkspaceRedirect()} />
				<Route path="/notifications" element={<NotificationsPage />} />
				<Route path="/invitations" element={<InvitationsPage />} />
			</Route>
			<Route
				path="/workspaces/:workspaceId"
				element={<WorkspaceLayout header={header} />}
			>
				<Route index element={<WorkspacePage />} />
				<Route path="dashboard" element={<DashboardPage />} />
				<Route path="transactions" element={<TransactionsPage />} />
				<Route path="categories" element={<CategoriesPage />} />
				<Route path="saving-goals" element={<SavingGoalsPage />} />
				<Route path="budgets" element={<BudgetsPage />} />
			</Route>
			<Route path="/" element={activeWorkspaceRedirect()} />
			<Route path="/dashboard" element={activeWorkspaceRedirect("/dashboard")} />
			<Route path="/transactions" element={activeWorkspaceRedirect("/transactions")} />
			<Route path="/categories" element={activeWorkspaceRedirect("/categories")} />
			<Route path="/saving-goals" element={activeWorkspaceRedirect("/saving-goals")} />
			<Route path="/budgets" element={activeWorkspaceRedirect("/budgets")} />
			<Route path="*" element={activeWorkspaceRedirect()} />
		</Routes>
	);
}

export default App;
