import { NavLink, Outlet } from "react-router-dom";
import { Header } from "../auth/Header";

const ADMIN_NAV_ITEMS = [
	{ to: "/admin", label: "Overview", end: true },
	{ to: "/admin/users", label: "Users", end: false },
	{ to: "/admin/workspaces", label: "Workspaces", end: false },
	{ to: "/admin/broadcasts", label: "Announcements", end: false },
];

export function AdminLayout() {
	return (
		<div>
			<Header />

			<nav
				aria-label="Admin navigation"
				style={{
					display: "flex",
					flexWrap: "wrap",
					gap: "1rem",
					margin: "1rem 0",
					paddingBottom: "0.75rem",
					borderBottom: "1px solid #ddd",
				}}
			>
				{ADMIN_NAV_ITEMS.map((item) => (
					<NavLink
						key={item.to}
						to={item.to}
						end={item.end}
						style={({ isActive }) => ({
							fontWeight: isActive ? "bold" : "normal",
							textDecoration: isActive ? "underline" : "none",
						})}
					>
						{item.label}
					</NavLink>
				))}
			</nav>

			<main>
				<Outlet />
			</main>
		</div>
	);
}