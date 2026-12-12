import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import { BRAND_ASSETS, BRAND_FLOWERS, BRAND_NAME, BRAND_TAGLINE } from "../../lib/brand";
import { Card } from "../ui/Primitives";

interface AuthLayoutProps {
	title: string;
	subtitle?: ReactNode;
	children: ReactNode;
	footer?: ReactNode;
}

/** Shared shell for every guest/auth screen: brand hero on the left, form card on the right. */
export function AuthLayout({ title, subtitle, children, footer }: AuthLayoutProps) {
	return (
		<div className="grid min-h-screen lg:grid-cols-[minmax(0,1fr)_minmax(26rem,34rem)]">
			<aside className="relative hidden overflow-hidden bg-ink-900 px-10 py-12 lg:flex lg:flex-col lg:justify-between xl:px-16">
				<div
					aria-hidden="true"
					className="pointer-events-none absolute -right-24 -top-24 h-80 w-80 rounded-full bg-brand-500/20 blur-3xl"
				/>
				<div
					aria-hidden="true"
					className="pointer-events-none absolute -bottom-24 -left-16 h-72 w-72 rounded-full bg-money-500/20 blur-3xl"
				/>

				<Link
					to="/login"
					className="relative flex items-center gap-3 no-underline hover:no-underline"
				>
					<span className="grid h-12 w-12 place-items-center overflow-hidden rounded-2xl bg-white ring-1 ring-brand-300">
						<img src={BRAND_ASSETS.logo} alt="" className="h-11 w-11 object-contain" />
					</span>
					<span>
						<span className="block font-display text-2xl font-semibold text-white">
							{BRAND_NAME}
						</span>
						<span className="block text-sm text-brand-200">{BRAND_TAGLINE}</span>
					</span>
				</Link>

				<div className="relative my-10">
					<img
						src={BRAND_FLOWERS.blue}
						alt=""
						aria-hidden="true"
						loading="lazy"
						className="pointer-events-none absolute -left-16 top-4 w-20 opacity-70"
					/>
					<img
						src={BRAND_FLOWERS.purple}
						alt=""
						aria-hidden="true"
						loading="lazy"
						className="pointer-events-none absolute -bottom-10 -right-20 w-28 opacity-60"
					/>

					<div className="relative mx-auto w-full max-w-sm">
						<img
							src={BRAND_FLOWERS.yellow}
							alt=""
							aria-hidden="true"
							loading="lazy"
							className="pointer-events-none absolute -left-20 -top-16 w-24 opacity-70"
						/>
						<img
							src={BRAND_ASSETS.dollarFrame}
							alt=""
							aria-hidden="true"
							loading="lazy"
							className="absolute -right-6 -top-12 w-24 rotate-6 rounded-xl shadow-float"
						/>
						<div className="rounded-[2.5rem] border-4 border-brand-400/70 bg-white px-6 pb-2 pt-6 shadow-float">
							<img
								src={BRAND_ASSETS.hero}
								alt="Mr. Krab$ holding a gold coin"
								className="mx-auto h-64 w-auto object-contain xl:h-72"
							/>
						</div>
						<img
							src={BRAND_ASSETS.coin}
							alt=""
							aria-hidden="true"
							className="absolute -bottom-6 -left-5 h-16 w-16 drop-shadow-lg"
						/>
						<img
							src={BRAND_ASSETS.clawLarge}
							alt=""
							aria-hidden="true"
							loading="lazy"
							className="absolute -bottom-14 -right-16 w-32 rotate-6 opacity-90"
						/>
					</div>

					<div className="mt-10 text-center">
						<p className="font-display text-2xl font-semibold text-white">
							Every coin counts.
						</p>
						<p className="mx-auto mt-2 max-w-sm text-sm text-ink-200">
							Track spending, grow your savings and keep your money where it
							belongs — with Mr. Krab$.
						</p>
					</div>
				</div>

				<div className="relative flex items-center gap-3 rounded-2xl border border-white/10 bg-white/5 p-4">
					<img
						src={BRAND_ASSETS.security}
						alt=""
						aria-hidden="true"
						className="h-10 w-10 rounded-xl bg-white object-contain p-1"
					/>
					<p className="text-xs text-ink-200">
						<strong className="text-white">Private by default.</strong> Your
						financial data belongs to you and your workspace.
					</p>
				</div>

				<img
					src={BRAND_FLOWERS.orange}
					alt=""
					aria-hidden="true"
					loading="lazy"
					className="pointer-events-none absolute -right-10 bottom-24 w-24 opacity-50"
				/>
			</aside>

			<main className="flex min-h-screen items-center justify-center px-4 py-10 sm:px-6">
				<div className="w-full max-w-md">
					<div className="mb-6 flex items-center justify-center gap-3 lg:hidden">
						<span className="grid h-11 w-11 place-items-center overflow-hidden rounded-xl bg-white ring-1 ring-brand-300">
							<img src={BRAND_ASSETS.logo} alt="" className="h-10 w-10 object-contain" />
						</span>
						<div>
							<p className="font-display text-xl font-semibold leading-tight text-ink-900">
								{BRAND_NAME}
							</p>
							<p className="text-xs text-ink-500">{BRAND_TAGLINE}</p>
						</div>
					</div>

					<Card padding="lg">
						<h1 className="text-2xl sm:text-3xl">{title}</h1>
						{subtitle && <p className="mt-2 text-sm text-ink-500">{subtitle}</p>}
						<div className="mt-6">{children}</div>
					</Card>

					{footer && (
						<div className="mt-6 text-center text-sm text-ink-500">{footer}</div>
					)}
				</div>
			</main>
		</div>
	);
}
