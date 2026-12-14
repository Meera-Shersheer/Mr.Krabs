import { useState } from "react";
import { Link, useLocation, useNavigate } from "react-router-dom";
import { AuthLayout } from "../../components/layout/AuthLayout";
import { Alert, Button, Field, Input } from "../../components/ui/Primitives";
import { useAuth } from "./useAuth";
import { API_BASE_URL, getFriendlyErrorMessage,} from "../../api/http";

export function LoginPage() {
	const { login, beginTwoFactorSetup } = useAuth();
	const navigate = useNavigate();
	const location = useLocation();
	const accountDeleted =
		(location.state as { accountDeleted?: boolean } | null)?.accountDeleted === true;

	const [email, setEmail] = useState("");
	const [password, setPassword] = useState("");
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const [requiresTwoFactor, setRequiresTwoFactor] = useState(false);
	const [twoFactorCode, setTwoFactorCode] = useState("");
	const [recoveryCode, setRecoveryCode] = useState("");
	const [useRecoveryCode, setUseRecoveryCode] = useState(false);

	const handleGoogleSignIn = () => {
	    const apiBaseUrl = API_BASE_URL.replace(/\/$/, "");
	    window.location.assign(`${apiBaseUrl}/auth/google`);
	};

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);

		if (!email.trim() || !password) {
			setError("Please enter your email and password.");
			return;
		}

		if (requiresTwoFactor) {
			const code = useRecoveryCode ? recoveryCode.trim() : twoFactorCode.trim();

			if (!code) {
				setError(
					useRecoveryCode
						? "Please enter your recovery code."
						: "Please enter your authenticator code."
				);
				return;
			}
		}

		setIsSaving(true);

		try {
			const response = await login({
				email: email.trim(),
				password,
				...(requiresTwoFactor
					? useRecoveryCode
						? { recoveryCode: recoveryCode.trim() }
						: { twoFactorCode: twoFactorCode.trim() }
					: {}),
			});

			if ("requiresTwoFactorSetup" in response) {
				beginTwoFactorSetup(response);
				navigate("/two-factor-setup");
			} else if ("requiresTwoFactor" in response) {
				setRequiresTwoFactor(true);
			}
		} catch (err) {
			setError(getFriendlyErrorMessage(err));
		} finally {
			setIsSaving(false);
		}
	};

	return (
		<AuthLayout
			title={requiresTwoFactor ? "Two-factor authentication" : "Log in"}
			subtitle={
				requiresTwoFactor
					? "Enter the code from your authenticator app to finish signing in."
					: "Welcome back to the Krusty Krab ledger."
			}
			footer={
				requiresTwoFactor ? (
					<Link
						to="/login"
						onClick={() => {
							setRequiresTwoFactor(false);
							setTwoFactorCode("");
							setRecoveryCode("");
							setUseRecoveryCode(false);
							setError(null);
						}}
					>
						Back to login
					</Link>
				) : (
					<>
						Don't have an account? <Link to="/signup">Sign up</Link>
					</>
				)
			}
		>
			{error && (
				<Alert tone="error" className="mb-4">
					{error}
				</Alert>
			)}
			{accountDeleted && (
				<Alert tone="success" className="mb-4">
					Your account and personal data have been deleted.
				</Alert>
			)}

			<form onSubmit={handleSubmit} className="space-y-4">
				{!requiresTwoFactor && (
					<>
						<Field label="Email" htmlFor="email">
							<Input
								id="email"
								type="email"
								autoComplete="email"
								value={email}
								onChange={(e) => setEmail(e.target.value)}
							/>
						</Field>

						<Field label="Password" htmlFor="password">
							<Input
								id="password"
								type="password"
								autoComplete="current-password"
								value={password}
								onChange={(e) => setPassword(e.target.value)}
							/>
						</Field>
					</>
				)}

				{requiresTwoFactor && (
					<>
						{useRecoveryCode ? (
							<Field
								label="Recovery code"
								htmlFor="recoveryCode"
								hint="Use one of the recovery codes you saved when you enabled 2FA."
							>
								<Input
									id="recoveryCode"
									type="text"
									autoComplete="off"
									value={recoveryCode}
									onChange={(e) => setRecoveryCode(e.target.value)}
								/>
							</Field>
						) : (
							<Field
								label="Authenticator code"
								htmlFor="twoFactorCode"
								hint="Open your authenticator app and enter the current six-digit code."
							>
								<Input
									id="twoFactorCode"
									type="text"
									inputMode="numeric"
									autoComplete="one-time-code"
									maxLength={6}
									value={twoFactorCode}
									onChange={(e) => setTwoFactorCode(e.target.value)}
								/>
							</Field>
						)}

						<Button
							type="button"
							variant="ghost"
							size="sm"
							className="px-0"
							onClick={() => {
								setUseRecoveryCode(!useRecoveryCode);
								setTwoFactorCode("");
								setRecoveryCode("");
								setError(null);
							}}
						>
							{useRecoveryCode
								? "Use authenticator code instead"
								: "Use a recovery code instead"}
						</Button>
					</>
				)}

				<Button type="submit" size="lg" isLoading={isSaving} className="w-full">
					{isSaving
						? "Please wait..."
						: requiresTwoFactor
							? "Verify and log in"
							: "Log in"}
				</Button>

				{requiresTwoFactor && (
					<Button
						type="button"
						variant="secondary"
						className="w-full"
						onClick={() => {
							setRequiresTwoFactor(false);
							setTwoFactorCode("");
							setRecoveryCode("");
							setUseRecoveryCode(false);
							setError(null);
						}}
					>
						Back to login
					</Button>
				)}
			</form>

			{!requiresTwoFactor && (
				<>
					<div className="my-5 flex items-center gap-3 text-xs font-semibold uppercase tracking-wide text-ink-400">
						<span className="h-px flex-1 bg-ink-200" />
						<span>or</span>
						<span className="h-px flex-1 bg-ink-200" />
					</div>

					<Button
						type="button"
						variant="secondary"
						className="w-full"
						onClick={handleGoogleSignIn}
					>
						Continue with Google
					</Button>

					<p className="mt-5 text-center text-sm">
						<Link to="/forgot-password">Forgot your password?</Link>
					</p>
				</>
			)}
		</AuthLayout>
	);
}
