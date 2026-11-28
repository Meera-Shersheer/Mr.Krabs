import { Link, Navigate, Route, Routes } from "react-router-dom";
import { AppLayout } from "./components/layout/AppLayout";
import { useAuth } from "./features/auth/AuthContext";
import { Header } from "./features/auth/Header";
import { LoginPage } from "./features/auth/LoginPage";
import { SignUpPage } from "./features/auth/SignUpPage";
import { BudgetsPage } from "./features/budgets/BudgetsPage";
import { CategoriesPage } from "./features/categories/CategoriesPage";
import { NotificationBell } from "./features/notifications/NotificationBell";
import { NotificationsPage } from "./features/notifications/NotificationsPage";
import { SavingGoalsPage } from "./features/savingGoals/SavingGoalsPage";
import { TransactionsPage } from "./features/transactions/TransactionsPage";
import { WorkspacePage } from "./features/workspaces/WorkspacePage";
import { WorkspaceSwitcher } from "./features/workspaces/WorkspaceSwitcher";

function App() {
	const { user } = useAuth();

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

	return (
		<AppLayout
			header={
				<div>
					<Header />
					<WorkspaceSwitcher />
					<NotificationBell />
				</div>
			}
		>
			<Routes>
				<Route path="/" element={<Navigate to="/transactions" replace />} />
				<Route path="/transactions" element={<TransactionsPage />} />
				<Route path="/categories" element={<CategoriesPage />} />
				<Route path="/saving-goals" element={<SavingGoalsPage />} />
				<Route path="/budgets" element={<BudgetsPage />} />
				<Route path="/workspaces" element={<WorkspacePage />} />
				<Route path="/notifications" element={<NotificationsPage />} />
				<Route path="*" element={<Navigate to="/transactions" replace />} />
			</Routes>
		</AppLayout>
	);
}

export default App;
