
import { NavLink, Outlet } from "react-router-dom";
import { Header } from "../auth/Header";

const ADMIN_NAV_ITEMS = [
    { to: "/admin", label: "Overview", end: true },
    { to: "/admin/users", label: "Users", end: false },
    { to: "/admin/workspaces", label: "Workspaces", end: false },
    { to: "/admin/broadcasts", label: "Announcements", end: false },
    { to: "/admin/compliance", label: "Compliance", end: false },
];

export function AdminLayout() {
    return (
        <div className="min-h-screen bg-sand-50">
            <Header />

            <div className="mx-auto w-full max-w-7xl px-4 py-6 sm:px-6 lg:px-8">
                <div className="mb-6">
                    <p className="text-xs font-bold uppercase tracking-[0.18em] text-money-700">
                        Administration
                    </p>
                    <h1 className="mt-1 text-2xl font-bold text-ink-900 sm:text-3xl">
                        Admin Portal
                    </h1>
                    <p className="mt-1 text-sm text-ink-500">
                        Manage users, workspaces, announcements, and compliance.
                    </p>
                </div>

                <nav
                    aria-label="Admin navigation"
                    className="mb-6 flex flex-wrap gap-2 border-b border-ink-200 pb-3"
                >
                    {ADMIN_NAV_ITEMS.map((item) => (
                        <NavLink
                            key={item.to}
                            to={item.to}
                            end={item.end}
                            className={({ isActive }) =>
                                [
                                    "rounded-xl px-4 py-2.5 text-sm font-semibold transition-colors",
                                    "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-money-500",
                                    isActive
                                        ? "bg-money-50 text-money-800 ring-1 ring-inset ring-money-200"
                                        : "text-ink-600 hover:bg-white hover:text-ink-900",
                                ].join(" ")
                            }
                        >
                            {item.label}
                        </NavLink>
                    ))}
                </nav>

                <main className="min-w-0">
                    <Outlet />
                </main>
            </div>
        </div>
    );
}
