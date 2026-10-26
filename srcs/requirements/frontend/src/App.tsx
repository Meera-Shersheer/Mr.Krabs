import { useState } from "react";
import { useAuth } from "./features/auth/AuthContext";
import { Header } from "./features/auth/Header";
import { LoginPage } from "./features/auth/LoginPage";
import { SignUpPage } from "./features/auth/SignUpPage";
import { TransactionsPage } from "./features/transactions/TransactionsPage";

function App() {
  const { user } = useAuth();
  const [showSignUp, setShowSignUp] = useState(false);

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
      <TransactionsPage />
    </div>
  );
}

export default App;