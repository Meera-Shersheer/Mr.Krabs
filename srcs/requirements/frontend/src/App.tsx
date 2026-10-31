import { useState } from "react";
import { useAuth } from "./features/auth/AuthContext";
import { Header } from "./features/auth/Header";
import { LoginPage } from "./features/auth/LoginPage";
import { SignUpPage } from "./features/auth/SignUpPage";
import { TransactionsPage } from "./features/transactions/TransactionsPage";
import { SavingGoalsPage } from "./features/savingGoals/SavingGoalsPage";

type Page = "transactions" | "goals";

function App() {
	const { user } = useAuth();
	const [showSignUp, setShowSignUp] = useState(false);
	const [page, setPage] = useState<Page>("transactions");

	if (!user) {
		return (
			<div>
				<Header />

				{showSignUp ? (
					<>
						<SignUpPage />
						<p>
							Already have an account?{" "}
							<button type="button" onClick={() => setShowSignUp(false)}>
								Log in
							</button>
						</p>
					</>
				) : (
					<>
						<LoginPage />
						<p>
							Don't have an account?{" "}
							<button type="button" onClick={() => setShowSignUp(true)}>
								Sign up
							</button>
						</p>
					</>
				)}
			</div>
		);
	}

	return (
		<div>
			<Header />

			<nav>
				<button
					type="button"
					onClick={() => setPage("transactions")}
					disabled={page === "transactions"}
				>
					Transactions
				</button>
				<button
					type="button"
					onClick={() => setPage("goals")}
					disabled={page === "goals"}
				>
					Saving goals
				</button>
			</nav>

			{page === "transactions" && <TransactionsPage />}
			{page === "goals" && <SavingGoalsPage />}
		</div>
	);
}

export default App;