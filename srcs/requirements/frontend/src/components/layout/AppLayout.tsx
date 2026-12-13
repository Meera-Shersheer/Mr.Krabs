import type { ReactNode } from "react";
import { Link, NavLink, Outlet } from "react-router-dom";
import { BRAND_NAME, BRAND_TAGLINE } from "../../lib/brand";
import { cn } from "../../lib/cn";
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
						label: "Workspace",
						end: true,
					},
				]
			: []),
		{ to: "/notifications", label: "Notifications", end: false },
		{ to: "/invitations", label: "Invitations", end: false },
		{ to: "/gdpr", label: "Privacy & GDPR", end: false },
	];

	return (
		<div className="flex min-h-screen flex-col bg-sand-100">
			<header className="border-b border-sand-200 bg-sand-50/95 backdrop-blur lg:sticky lg:top-0 lg:z-40">
				{header ?? <Header />}
				<nav aria-label="Main navigation" className="border-t border-sand-200/70">
					<ul className="mx-auto flex max-w-7xl flex-wrap items-center gap-1 px-4 py-2 sm:px-6 lg:flex-nowrap lg:overflow-x-auto lg:px-8">
						{navItems.map((item) => (
							<li key={item.to} className="shrink-0">
								<NavLink
									to={item.to}
									end={item.end}
									className={({ isActive }) =>
										cn(
											"inline-flex whitespace-nowrap rounded-full px-3 py-1.5 text-sm font-semibold no-underline transition hover:no-underline",
											isActive
												? "bg-money-600 text-white shadow-sm"
												: "text-ink-600 hover:bg-white hover:text-ink-900"
										)
									}
								>
									{item.label}
								</NavLink>
							</li>
						))}
					</ul>
				</nav>
			</header>

			<main className="mx-auto w-full max-w-7xl flex-1 px-4 py-6 sm:px-6 lg:px-8">
				{children ?? <Outlet />}
			</main>

			<footer className="mx-auto w-full max-w-7xl px-4 pb-28 pt-4 sm:px-6 sm:pb-10 lg:px-8">
				<div className="flex flex-col items-center justify-between gap-2 border-t border-sand-200 pt-6 text-xs text-ink-400 sm:flex-row">
					<p className="text-xs text-ink-400">
						{BRAND_NAME} — {BRAND_TAGLINE}
					</p>
					<p className="text-xs text-ink-400">Built for careful spenders.</p>
					<nav aria-label="Legal information" className="flex gap-4 text-xs">
						<Link to="/privacy">Privacy policy</Link>
						<Link to="/terms">Terms and conditions</Link>
					</nav>
				</div>
			</footer>
		</div>
	);
}
