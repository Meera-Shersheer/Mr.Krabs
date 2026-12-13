import { Navigate, Outlet } from "react-router-dom";
import { useAuth } from "../auth/useAuth";

export function AdminRoute() {
	const { user, isInitializing } = useAuth();

	if (isInitializing) {
		return <p>Loading...</p>;
	}

	if (!user) {
		return <Navigate to="/login" replace />;
	}

	if (!user.roles.includes("Admin")) {
		return <Navigate to="/transactions" replace />;
	}

	return <Outlet />;
}