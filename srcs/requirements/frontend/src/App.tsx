import { Navigate, Outlet, Route, Routes } from "react-router-dom";
import { useAuth } from "./features/auth/useAuth";
import { AppLayout } from "./components/layout/AppLayout";
import { Alert } from "./components/ui/Primitives";
import { AppShellSkeleton, AuthSkeleton, PageSkeleton } from "./components/ui/Skeletons";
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
import { PrivacyPolicyPage } from "./features/legal/PrivacyPolicyPage";
import { TermsPage } from "./features/legal/TermsPage";
import { GdprPage } from "./features/gdpr/GdprPage";
import { AdminRoute } from "./features/admin/AdminRoute";
import { AdminLayout } from "./features/admin/AdminLayout";
import { AdminDashboardPage } from "./features/admin/dashboard/AdminDashboardPage";
import { AdminUsersPage } from "./features/admin/users/AdminUsersPage";
import { AdminWorkspacesPage } from "./features/admin/workspaces/AdminWorkspacesPage";
import { AdminAnnouncementsPage } from "./features/admin/announcements/AdminAnnouncementsPage";
import { CompliancePage } from "./features/admin/compliance/CompliancePage";

function GuestRoute() {
  const { user, isInitializing } = useAuth();

  if (isInitializing) {
    return <AuthSkeleton />;
  }

  if (!user) {
    return <Outlet />;
  }

  return user.roles.includes("Admin")
    ? <Navigate to="/admin" replace />
    : <Navigate to="/transactions" replace />;
}

function ProtectedRoute() {
  const { user, isInitializing } = useAuth();

  if (isInitializing) {
    return <AppShellSkeleton />;
  }

  return user ? (
    <>
      <Outlet />
      <NotificationBell />
    </>
  ) : (
    <Navigate to="/login" replace />
  );
}

function EnrollmentRoute() {
  const { enrollmentToken } = useAuth();

  return enrollmentToken ? <TwoFactorSetupPage /> : <Navigate to="/login" replace />;
}

export default App;

function App() {

    const { user } = useAuth();

    const {
        activeWorkspaceId,
        personalWorkspace,
        isLoading,
        error,
    } = useWorkspace();

    const header = (
        <>
            <Header />
            <WorkspaceSwitcher />
        </>
    );

    const activeWorkspaceRedirect = (path = "/dashboard") => {
        if (isLoading) return <PageSkeleton showFilters={false} />;
        if (error) {
            return (
                <Alert tone="error" title="Could not load workspaces">
                    {error}
                </Alert>
            );
        }
        <div>
            <Header />
            <WorkspaceSwitcher />
            <NotificationBell />
        </div>


        const targetWorkspaceId = activeWorkspaceId ?? personalWorkspace?.id;

        if (!targetWorkspaceId) {
            return (
                <Alert tone="warning" title="Workspace missing">
                    Your personal workspace could not be found.
                </Alert>
            );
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
            <Route path="/privacy" element={<PrivacyPolicyPage />} />
            <Route path="/terms" element={<TermsPage />} />

            <Route element={<AdminRoute />}>
        	    <Route path="/admin" element={<AdminLayout />}>
        		<Route index element={<AdminDashboardPage />} />
        	    <Route path="users" element={<AdminUsersPage />} />
                <Route path="workspaces" element={<AdminWorkspacesPage />}/>
        		<Route path="broadcasts" element={<AdminAnnouncementsPage/>}/>
        	    <Route path="compliance" element={<CompliancePage />} />
            </Route>



            {/* <AdminAnnouncementsPage /> */}
        </Route>
			{/* Guest routes - no application header or navigation */}
			<Route element={<GuestRoute />}>
			    <Route path="/login" element={<LoginPage />} />
			    <Route path="/signup" element={<SignUpPage />} />
			    <Route path="/forgot-password" element={<ForgotPasswordPage />} />
			    <Route path="/reset-password" element={<ResetPasswordPage />} />
			</Route>
				
			{/* Authentication-related routes */}
			<Route path="/confirm-email" element={<ConfirmEmailPage />} />
			<Route path="/two-factor-setup" element={<EnrollmentRoute />} />
			<Route path="/auth/google/callback" element={<GoogleCallbackPage />} />

            {/* All authenticated routes */}
            <Route element={<ProtectedRoute />}>
                <Route
                    element={
                        <AppLayout
                            header={header}
                            workspaceId={activeWorkspaceId ?? undefined}
                        />
                    }
                >
                    <Route path="/gdpr" element={<GdprPage />} />
                    <Route path="/" element={user?.roles.includes("Admin") ? <Navigate to="/admin" replace /> : activeWorkspaceRedirect() }/>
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
            </Route>

            {/* Fallback for unknown URLs */}
            <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
    );
}
