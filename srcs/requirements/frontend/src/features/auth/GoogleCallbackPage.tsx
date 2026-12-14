import { useCallback, useRef, useEffect, useState } from "react";
import type { FormEvent } from "react";
import { useNavigate, useSearchParams } from "react-router-dom";
import { ApiError } from "../../api/http";
import { AuthLayout } from "../../components/layout/AuthLayout";
import { Alert, Button, Field, Input, Spinner } from "../../components/ui/Primitives";
import { useAuth } from "./useAuth";
import { authService } from "./authService";
import type { GoogleLoginDto } from "./types";

type CallbackStage = "loading" | "twoFactor" | "link" | "error";

export function GoogleCallbackPage() {
	const { completeExternalLogin, beginTwoFactorSetup } = useAuth();
	const navigate = useNavigate();
	const [searchParams] = useSearchParams();

	const oauth = searchParams.get("oauth");
	const autoCompletionStarted = useRef(false);

	const [isSaving, setIsSaving] = useState(false);

	const [linkPassword, setLinkPassword] = useState("");
	const [twoFactorCode, setTwoFactorCode] = useState("");
	const [recoveryCode, setRecoveryCode] = useState("");
	const [useRecoveryCode, setUseRecoveryCode] = useState(false);

	const [stage, setStage] = useState<CallbackStage>(() => {
		if (oauth === "error") return "error";
		if (oauth !== "google") return "error";
		return "loading";
	});

	const [error, setError] = useState<string | null>(() => {
		if (oauth === "error") {
			return "Google sign-in was cancelled or failed. Please try again.";
		}

		if (oauth !== "google") {
			return "Invalid Google authentication callback.";
		}

		return null;
	});

	const completeGoogle = useCallback(
		async (dto: GoogleLoginDto) => {
			try {
				const response = await authService.googleComplete(dto);

				if ("token" in response) {
					completeExternalLogin(response);
					navigate("/transactions", { replace: true });
					return;
				}

				if ("requiresTwoFactorSetup" in response) {
				    beginTwoFactorSetup(response);
				    navigate("/two-factor-setup", { replace: true });
				    return;
				}
				
				if ("requiresTwoFactor" in response) {
				    setError(null);
				    setStage("twoFactor");
				    return;
				}
				
				if ("requiresAccountLink" in response) {
				    setStage("link");
				}
			} catch (err) {
				if (err instanceof ApiError && err.status === 409) {
					setStage("link");
					return;
				}

				const submittedCredentials = Boolean(
					dto.password || dto.twoFactorCode || dto.recoveryCode
				);

				if (
					err instanceof ApiError &&
					err.status === 401 &&
					err.message === "Invalid credentials." &&
					submittedCredentials
				) {
					// Keep the current form visible so the user can retry.
					setError(err.message);
					return;
				}

				setStage("error");
				setError(err instanceof Error ? err.message : "Google sign-in failed.");
			} finally {
				setIsSaving(false);
			}
		},
		[beginTwoFactorSetup, completeExternalLogin, navigate]
	);

	// Complete Google authentication when the backend redirects here.
	useEffect(() => {
		if (oauth !== "google" || autoCompletionStarted.current) {
			return;
		}

		const timeoutId = window.setTimeout(() => {
			if (autoCompletionStarted.current) {
				return;
			}

			autoCompletionStarted.current = true;
			void completeGoogle({});
		}, 0);

		return () => {
			window.clearTimeout(timeoutId);
		};
	}, [oauth, completeGoogle]);

	const handleLinkSubmit = (e: FormEvent) => {
		e.preventDefault();

		if (!linkPassword.trim()) {
			setError("Please enter your existing account password.");
			return;
		}
		setError(null);
		setIsSaving(true);
		void completeGoogle({ password: linkPassword });
	};

	const handleTwoFactorSubmit = (e: FormEvent) => {
		e.preventDefault();

		const code = useRecoveryCode ? recoveryCode.trim() : twoFactorCode.trim();

		if (!code) {
			setError(
				useRecoveryCode
					? "Please enter your recovery code."
					: "Please enter your authenticator code."
			);
			return;
		}
		setError(null);
		setIsSaving(true);

		void completeGoogle({
			...(linkPassword ? { password: linkPassword } : {}),
			...(useRecoveryCode ? { recoveryCode: code } : { twoFactorCode: code }),
		});
	};

	if (stage === "loading") {
		return (
			<AuthLayout
				title="Completing Google sign-in"
				subtitle="Hang tight while we confirm your account."
			>
				<div
					role="status"
					aria-label="Completing Google sign-in"
					className="flex items-center gap-3 rounded-xl bg-sand-50 px-4 py-4 text-sm text-ink-600"
				>
					<Spinner className="h-5 w-5 text-money-600" />
					<span>Completing Google sign-in...</span>
				</div>
			</AuthLayout>
		);
	}

	if (stage === "error") {
		return (
			<AuthLayout
				title="Google sign-in failed"
				subtitle="You can try again from the login screen."
			>
				{error && <Alert tone="error">{error}</Alert>}
				<Button
					type="button"
					size="lg"
					className="mt-5 w-full"
					onClick={() => navigate("/login", { replace: true })}
				>
					Back to login
				</Button>
			</AuthLayout>
		);
	}

	if (stage === "link") {
		return (
			<AuthLayout
				title="Link your existing account"
				subtitle="An account with this Google email already exists. Enter its password to link it."
			>
				<form onSubmit={handleLinkSubmit} className="space-y-4">
					<Field label="Account password" htmlFor="linkPassword">
						<Input
							id="linkPassword"
							type="password"
							autoComplete="current-password"
							value={linkPassword}
							onChange={(e) => setLinkPassword(e.target.value)}
						/>
					</Field>

					{error && <Alert tone="error">{error}</Alert>}

					<Button type="submit" size="lg" isLoading={isSaving} className="w-full">
						{isSaving ? "Please wait..." : "Link account"}
					</Button>
				</form>
			</AuthLayout>
		);
	}

	return (
		<AuthLayout
			title="Two-factor authentication"
			subtitle="Enter the code from your authenticator app to finish signing in."
		>
			<form onSubmit={handleTwoFactorSubmit} className="space-y-4">
				{useRecoveryCode ? (
					<Field label="Recovery code" htmlFor="recoveryCode">
						<Input
							id="recoveryCode"
							type="text"
							autoComplete="off"
							value={recoveryCode}
							onChange={(e) => setRecoveryCode(e.target.value)}
						/>
					</Field>
				) : (
					<Field label="Authenticator code" htmlFor="twoFactorCode">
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

				{error && <Alert tone="error">{error}</Alert>}

				<Button type="submit" size="lg" isLoading={isSaving} className="w-full">
					{isSaving ? "Verifying..." : "Verify and log in"}
				</Button>
			</form>
		</AuthLayout>
	);
}
