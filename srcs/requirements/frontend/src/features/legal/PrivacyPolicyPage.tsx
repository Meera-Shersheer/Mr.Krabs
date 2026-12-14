import { Link } from "react-router-dom";
import { BRAND_ASSETS, BRAND_NAME, BRAND_TAGLINE } from "../../lib/brand";

export function PrivacyPolicyPage() {
	return (
		<div className="min-h-screen bg-sand-100">
			<header className="border-b border-sand-200 bg-sand-50/95">
				<div className="mx-auto flex max-w-5xl items-center justify-between gap-4 px-4 py-4 sm:px-6">
					<div className="flex items-center gap-3">
						<img src={BRAND_ASSETS.logo} alt="" className="h-10 w-10 object-contain" />
						<span>
							<span className="block font-display text-lg font-semibold text-ink-900">
								{BRAND_NAME}
							</span>
							<span className="block text-xs text-ink-500">{BRAND_TAGLINE}</span>
						</span>
					</div>
					<Link to="/dashboard" className="text-sm">
						Return to dashboard
					</Link>
				</div>
			</header>

			<main className="mx-auto w-full max-w-5xl px-4 py-8 sm:px-6 sm:py-12">
				<article className="rounded-3xl border border-sand-200 bg-white p-5 shadow-card sm:p-8 lg:p-10">
					<div className="max-w-3xl">
						<p className="text-sm font-semibold uppercase tracking-[0.16em] text-money-700">
							Legal information
						</p>
						<h1 className="mt-2">Privacy policy</h1>
						<p className="mt-3 text-base">
							How Mr. Krab$ handles account, financial, and workspace information.
						</p>
					</div>

					<div className="mt-8 divide-y divide-sand-200">
						<section className="py-6 first:pt-0">
							<h2 className="text-xl sm:text-2xl">1. Information we handle</h2>
							<p className="mt-3 leading-7">
								When you use the service, we process information you provide,
								such as your name, email address, and account details. We also
								process the financial records you add, including transactions,
								categories, budgets, savings goals, and contributions.
							</p>
							<p className="mt-3 leading-7">
								Using shared workspaces may also create membership, invitation,
								and notification records. Authentication and security
								information is processed to operate and protect your account.
							</p>
						</section>

						<section className="py-6">
							<h2 className="text-xl sm:text-2xl">2. How information is used</h2>
							<ul className="mt-3 list-disc space-y-2 pl-6 text-ink-600">
								<li>To create and manage your account and provide the features you use.</li>
								<li>To operate workspaces, sharing, invitations, notifications, and account security.</li>
								<li>To respond to data export and account deletion requests and maintain the service.</li>
								<li>To meet legal obligations and protect the service and its users.</li>
							</ul>
						</section>

						<section className="py-6">
							<h2 className="text-xl sm:text-2xl">3. Sharing and workspaces</h2>
							<p className="mt-3 leading-7">
								Information in a shared workspace may be visible to other
								members according to their workspace access. Review workspace
								membership and sharing before adding financial information.
							</p>
							<p className="mt-3 leading-7">
								Information may be processed by providers that help operate the
								service, or disclosed when required by law or needed to protect
								rights and safety.
							</p>
						</section>

						<section className="py-6">
							<h2 className="text-xl sm:text-2xl">4. Your choices and data requests</h2>
							<p className="mt-3 leading-7">
								You can request a report of personal data or a financial-data
								export. Account deletion requests are reviewed; an approved
								request requires password confirmation before deletion. Some
								information associated with shared workspaces may need to be
								handled to preserve other members' records.
							</p>
							<p className="mt-3 leading-7">
								Depending on your location, applicable privacy laws may give
								you rights to access, correct, delete, restrict, object to, or
								receive a copy of your personal information. You may also have
								the right to complain to a data protection authority.
							</p>
						</section>

						<section className="py-6">
							<h2 className="text-xl sm:text-2xl">5. Retention and security</h2>
							<p className="mt-3 leading-7">
								We retain information for as long as needed to provide the
								service, handle requests, resolve disputes, and meet legal
								obligations. Retention may vary depending on the type of
								information and workspace relationships.
							</p>
							<p className="mt-3 leading-7">
								If an account is banned, we retain the email address and other
								account identifiers for as long as needed to enforce the ban,
								protect the service, and meet legal obligations. We do not use
								this retention to allow the banned account to sign in.
							</p>
							<p className="mt-3 leading-7">
								We use measures intended to protect information, but no online
								service can guarantee absolute security.
							</p>
						</section>

						<section className="py-6">
							<h2 className="text-xl sm:text-2xl">6. Children's privacy</h2>
							<p className="mt-3 leading-7">
								The service is not intended for children who are not permitted
								to use it under the laws that apply to them. If you believe a
								child has provided personal information, contact the service
								operator.
							</p>
						</section>

						<section className="py-6 last:pb-0">
							<h2 className="text-xl sm:text-2xl">7. Changes and contact</h2>
							<p className="mt-3 leading-7">
								We may update this notice as the service changes. Check this
								page for the current version. For privacy questions or
								requests, contact the service operator through the support
								channel provided with the service.
							</p>
						</section>
					</div>

				</article>
			</main>
		</div>
	);
}
