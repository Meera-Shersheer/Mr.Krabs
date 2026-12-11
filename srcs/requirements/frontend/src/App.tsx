
import { Navigate, Outlet, Route, Routes } from "react-router-dom";
import { useAuth } from "./features/auth/useAuth";
import { AppLayout } from "./components/layout/AppLayout";
import { LoginPage } from "./features/auth/LoginPage";
import { SignUpPage } from "./features/auth/SignUpPage";
import { TransactionsPage } from "./features/transactions/TransactionsPage";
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
          <Route path="/transactions" element={<TransactionsPage />} />
        </Route>

        <Route path="/" element={<Navigate to="/transactions" replace />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
      <Route path="/auth/google/callback" element={<GoogleCallbackPage />}/>
    </Routes>
  );
  }

export default App;