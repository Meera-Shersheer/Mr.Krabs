
import { Navigate, Outlet, Route, Routes } from "react-router-dom";
import { useAuth } from "./features/auth/AuthContext";
import { AppLayout } from "./components/layout/AppLayout";
import { LoginPage } from "./features/auth/LoginPage";
import { SignUpPage } from "./features/auth/SignUpPage";
import { TransactionsPage } from "./features/transactions/TransactionsPage";
import { ConfirmEmailPage } from "./features/auth/ConfirmEmailPage";
import { ForgotPasswordPage } from "./features/auth/ForgotPasswordPage";
import { ResetPasswordPage } from "./features/auth/ResetPasswordPage";
import { GoogleCallbackPage } from "./features/auth/GoogleCallbackPage";

function GuestRoute() {
  const { user } = useAuth();

  return user ? <Navigate to="/transactions" replace /> : <Outlet />;
}

function ProtectedRoute() {
  const { user } = useAuth();

  return user ? <Outlet /> : <Navigate to="/login" replace />;
}

function App() {
  return (
    <Routes>
      <Route element={<AppLayout />}>
        <Route path="/confirm-email" element={<ConfirmEmailPage />} />
        
        <Route element={<GuestRoute />}>
          <Route path="/login" element={<LoginPage />} />
          <Route path="/signup" element={<SignUpPage />} />
          <Route path="/forgot-password" element={<ForgotPasswordPage />} />
          <Route path="/reset-password" element={<ResetPasswordPage />} />
          <Route path="/auth/google/callback" element={<GoogleCallbackPage />}/>
        </Route>

        <Route element={<ProtectedRoute />}>
          <Route path="/transactions" element={<TransactionsPage />} />
        </Route>

        <Route path="/" element={<Navigate to="/transactions" replace />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
    </Routes>
  );
  }

export default App;