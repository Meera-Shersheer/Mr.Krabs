import type { ReactNode } from "react";
import { NavLink } from "react-router-dom";

const NAV_ITEMS = [
	{ to: "/transactions", label: "Transactions" },
	{ to: "/categories", label: "Categories" },
	{ to: "/saving-goals", label: "Saving goals" },
	{ to: "/budgets", label: "Budgets" },
	{ to: "/workspaces", label: "Workspaces" },
	{ to: "/notifications", label: "Notifications" },
];

interface AppLayoutProps {
	/** Header content (brand, user menu, workspace switcher). */
	header?: ReactNode;
	children: ReactNode;
}

/**
 * App shell: header, navigation and the page container.
 * It is feature-agnostic on purpose — it must not import from `features/`.
 */
export function AppLayout({ header, children }: AppLayoutProps) {
	return (
		<div>
			{header}

			<nav style={{ margin: "1rem 0", paddingBottom: "0.5rem", borderBottom: "1px solid #ddd" }}>
				{NAV_ITEMS.map((item) => (
					<NavLink
						key={item.to}
						to={item.to}
						style={({ isActive }) => ({
							marginRight: "1rem",
							fontWeight: isActive ? "bold" : "normal",
						})}
					>
						{item.label}
					</NavLink>
				))}
			</nav>

			<main>{children}</main>
		</div>
	);
}
