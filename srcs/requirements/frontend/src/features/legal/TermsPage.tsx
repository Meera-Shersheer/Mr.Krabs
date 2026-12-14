import { Link } from "react-router-dom";
import { BRAND_ASSETS, BRAND_NAME, BRAND_TAGLINE } from "../../lib/brand";

export function TermsPage() {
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
						<h1 className="mt-2">Terms and conditions</h1>
						<p className="mt-3 text-base">
							The general rules for using Mr. Krab$ and its financial-tracking features.
						</p>
					</div>

					<div className="mt-8 divide-y divide-sand-200">
						<section className="py-6 first:pt-0">
							<h2 className="text-xl sm:text-2xl">1. About the service</h2>
							<p className="mt-3 leading-7">
								Mr. Krab$ is a financial-tracking tool for recording and
								organizing information such as transactions, budgets,
								categories, savings goals, and shared workspaces. It is not a
								bank, payment service, accountant, or financial adviser, and it
								does not provide financial, tax, or investment advice.
							</p>
						</section>

						<section className="py-6">
							<h2 className="text-xl sm:text-2xl">2. Your account</h2>
							<ul className="mt-3 list-disc space-y-2 pl-6 text-ink-600">
								<li>Provide accurate account information and keep it up to date.</li>
								<li>Keep your sign-in credentials private and promptly report suspected unauthorized access.</li>
								<li>You are responsible for activity carried out through your account, except where applicable law provides otherwise.</li>
							</ul>
						</section>

						<section className="py-6">
							<h2 className="text-xl sm:text-2xl">3. Your information and workspaces</h2>
							<p className="mt-3 leading-7">
								You are responsible for the information you enter and for
								deciding what to share. Workspace access may allow other members
								to see or manage information according to their roles. Make
								sure you have the right to add information and invite other
								people.
							</p>
							<p className="mt-3 leading-7">
								You retain any rights you have in information you submit. You
								give the service permission to host, process, and display it as
								needed to provide and protect the features you use.
							</p>
						</section>

						<section className="py-6">
							<h2 className="text-xl sm:text-2xl">4. Acceptable use</h2>
							<p className="mt-3 leading-7">You must not use the service to:</p>
							<ul className="mt-3 list-disc space-y-2 pl-6 text-ink-600">
								<li>Break the law, violate another person's rights, or submit information you are not authorized to use.</li>
								<li>Interfere with the service, attempt unauthorized access, or disrupt other users.</li>
								<li>Upload malicious code or misuse workspace invitations and access.</li>
							</ul>
							<p className="mt-3 leading-7">
								We may suspend or ban accounts that violate these terms or
								threaten the service or its users. If an account is banned, we
								may retain its email address and other account identifiers as
								described in the <Link className="text-money-700 underline" to="/privacy">Privacy Policy</Link>,
								including to enforce the ban and prevent attempts to evade it.
							</p>
						</section>

						<section className="py-6">
							<h2 className="text-xl sm:text-2xl">5. Availability and changes</h2>
							<p className="mt-3 leading-7">
								We may update, suspend, or discontinue parts of the service to
								maintain, improve, or protect it. We do not promise
								uninterrupted or error-free availability.
							</p>
						</section>

						<section className="py-6">
							<h2 className="text-xl sm:text-2xl">6. Ending use</h2>
							<p className="mt-3 leading-7">
								You may stop using the service and may request account deletion
								through the available privacy process. Deletion requests may
								require review and confirmation. Ending use does not remove
								information that must be retained or handled to protect other
								workspace members or comply with law.
							</p>
						</section>

						<section className="py-6">
							<h2 className="text-xl sm:text-2xl">7. Disclaimers and liability</h2>
							<p className="mt-3 leading-7">
								To the extent permitted by law, the service is provided as
								available and without warranties not expressly stated here.
								Nothing in these terms excludes rights or remedies that cannot
								legally be excluded, or limits liability where the law does not
								allow it.
							</p>
						</section>

						<section className="py-6 last:pb-0">
							<h2 className="text-xl sm:text-2xl">8. Updates and questions</h2>
							<p className="mt-3 leading-7">
								We may revise these terms as the service changes. Continued use
								after updated terms take effect means you accept them to the
								extent permitted by applicable law. For questions, contact the
								service operator through the support channel provided with the
								service.
							</p>
						</section>
					</div>

				</article>
			</main>
		</div>
	);
}
