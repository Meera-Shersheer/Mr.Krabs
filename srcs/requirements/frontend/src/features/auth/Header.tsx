import { Link } from "react-router-dom";
import { BRAND_ASSETS, BRAND_NAME } from "../../lib/brand";
import { Button } from "../../components/ui/Primitives";
import { RealtimeStatus } from "../realtime/RealtimeStatus";
import { useAuth } from "./useAuth";

export function Header() {
	const { user, logout } = useAuth();

	return (
		<header className="bg-transparent">
			<div className="mx-auto flex max-w-7xl items-center justify-between gap-3 px-4 py-3 sm:px-6 lg:px-8">
				<Link
					to={user ? "/dashboard" : "/login"}
					className="flex min-w-0 items-center gap-3 no-underline hover:no-underline"
				>
					<span className="grid h-10 w-10 shrink-0 place-items-center overflow-hidden rounded-xl bg-white ring-1 ring-brand-300">
						<img src={BRAND_ASSETS.logo} alt="" className="h-9 w-9 object-contain" />
					</span>
					<span className="min-w-0">
						<span className="block truncate font-display text-lg font-semibold leading-tight text-ink-900">
							{BRAND_NAME}
						</span>
						<span className="hidden text-xs text-ink-500 sm:block">
							Financial tracker
						</span>
					</span>
				</Link>

				{user && (
					<div className="flex items-center gap-2 sm:gap-3">
						<RealtimeStatus />
						<span className="flex items-center gap-2 rounded-full bg-white p-1 ring-1 ring-ink-100 sm:py-1 sm:pl-1 sm:pr-3">
							<img
								src={BRAND_ASSETS.avatar}
								alt=""
								aria-hidden="true"
								className="h-8 w-8 shrink-0 rounded-full bg-sand-50 object-contain ring-1 ring-ink-100"
							/>
							<span className="hidden max-w-32 truncate text-sm font-semibold text-ink-700 sm:block">
								{user.username}
							</span>
						</span>
						<Button variant="secondary" size="sm" onClick={logout}>
							Log out
						</Button>
					</div>
				)}
			</div>
		</header>
	);
}
