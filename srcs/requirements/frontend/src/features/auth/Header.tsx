import { RealtimeStatus } from "../realtime/RealtimeStatus";
import { useAuth } from "./AuthContext";

export function Header() {
	const { user, logout } = useAuth();

	return (
		<header>
			<h1>Financial Tracker</h1>
			{user && (
				<div>
					<RealtimeStatus />
					<span>{user.username}</span>{" "}
					<button type="button" onClick={logout}>
						Log out
					</button>
				</div>
			)}
		</header>
	);
}