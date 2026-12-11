import type { ReactNode } from "react";
import { NavLink, Outlet } from "react-router-dom";
import { Header } from "../../features/auth/Header";

const WORKSPACE_NAV_ITEMS = [
	{ path: "dashboard", label: "Dashboard" },
	{ path: "transactions", label: "Transactions" },
	{ path: "categories", label: "Categories" },
	{ path: "saving-goals", label: "Saving goals" },
	{ path: "budgets", label: "Budgets" },
];

interface AppLayoutProps {
	/** Header content (brand, user menu, workspace switcher). */
	header?: ReactNode;
	workspaceId?: number;
	children?: ReactNode;
}

/**
 * App shell: header, navigation and the page container.
 * It is feature-agnostic on purpose — it must not import from `features/`.
 */
export function AppLayout({ header, workspaceId, children }: AppLayoutProps) {
	const workspaceNavItems = workspaceId
		? WORKSPACE_NAV_ITEMS.map((item) => ({
				to: `/workspaces/${workspaceId}/${item.path}`,
				label: item.label,
				end: false,
			}))
		: [];
	const navItems = [
		...workspaceNavItems,
		...(workspaceId
			? [
					{
						to: `/workspaces/${workspaceId}`,
						label: "Workspace details",
						end: true,
					},
				]
			: []),
		{ to: "/notifications", label: "Notifications", end: false },
		{ to: "/invitations", label: "Invitations", end: false },
	];

	return (
	    <div>
	        {header ?? <Header />}
	
	        <nav
	            style={{
	                margin: "1rem 0",
	                paddingBottom: "0.5rem",
	                borderBottom: "1px solid #ddd",
	            }}
	        >
	            {navItems.map((item) => (
	                <NavLink
	                    key={item.to}
	                    to={item.to}
	                    end={item.end}
	                    style={({ isActive }) => ({
	                        marginRight: "1rem",
	                        fontWeight: isActive ? "bold" : "normal",
	                    })}
	                >
	                    {item.label}
	                </NavLink>
	            ))}
	        </nav>
			
	        <main>{children ?? <Outlet />}</main>
	    </div>
	);
}
