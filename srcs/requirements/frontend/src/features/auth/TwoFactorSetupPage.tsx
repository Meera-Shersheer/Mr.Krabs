import { useEffect, useState } from "react";
import QRCode from "qrcode";
import { useNavigate } from "react-router-dom";
import { AuthLayout } from "../../components/layout/AuthLayout";
import { Alert, Button, Field, Input } from "../../components/ui/Primitives";
import { useAuth } from "./useAuth";
import { authService } from "./authService";
import type { AuthResponse } from "./types";

const ISSUER = "Mr. Krabs";

export function TwoFactorSetupPage() {
	const { enrollmentToken, enrollmentEmail, completeExternalLogin, clearTwoFactorSetup } =
		useAuth();

	const navigate = useNavigate();

	const [sharedKey, setSharedKey] = useState("");
	const [code, setCode] = useState("");
	const [recoveryCodes, setRecoveryCodes] = useState<string[]>([]);
	const [session, setSession] = useState<AuthResponse | null>(null);

	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);
	const [savedCodes, setSavedCodes] = useState(false);

	const otpAuthUrl = sharedKey
		? `otpauth://totp/${encodeURIComponent(
				`${ISSUER}:${enrollmentEmail ?? ""}`
			)}?${new URLSearchParams({
				secret: sharedKey,
				issuer: ISSUER,
				algorithm: "SHA1",
				digits: "6",
				period: "30",
			}).toString()}`
		: "";

	const [qrCodeDataUrl, setQrCodeDataUrl] = useState("");

	useEffect(() => {
		if (!otpAuthUrl) return;

		let cancelled = false;

		QRCode.toDataURL(otpAuthUrl, {
			width: 220,
			margin: 2,
			errorCorrectionLevel: "M",
		})
			.then((url) => {
				if (!cancelled) {
					setQrCodeDataUrl(url);
				}
			})
			.catch(() => {
				if (!cancelled) {
					setQrCodeDataUrl("");
				}
			});

		return () => {
			cancelled = true;
		};
	}, [otpAuthUrl]);

	const handleSetup = async () => {
		if (!enrollmentToken) {
			setError("Your enrollment session has expired. Please log in again.");
			return;
		}

		setError(null);
		setIsSaving(true);

		try {
			const response = await authService.setupTwoFactor(enrollmentToken);
			setSharedKey(response.sharedKey);
		} catch (err) {
			setError(err instanceof Error ? err.message : "Could not start 2FA setup.");
		} finally {
			setIsSaving(false);
		}
	};

	const handleEnable = async (e: React.FormEvent) => {
		e.preventDefault();

		if (!/^\d{6}$/.test(code)) {
			setError("Enter a valid six-digit authenticator code.");
			return;
		}

		if (!enrollmentToken) {
			setError("Your enrollment session has expired. Please log in again.");
			return;
		}

		setError(null);
		setIsSaving(true);

		try {
			const response = await authService.enableTwoFactor(enrollmentToken, {
				twoFactorCode: code,
			});

			setRecoveryCodes(response.recoveryCodes);
			setSession(response.session);
		} catch (err) {
			setError(
				err instanceof Error
					? err.message
					: "Could not verify the authenticator code."
			);
		} finally {
			setIsSaving(false);
		}
	};

	const handleContinue = () => {
		if (!savedCodes || !session) return;

		completeExternalLogin(session);
		clearTwoFactorSetup();
		navigate("/transactions", { replace: true });
	};

	if (recoveryCodes.length > 0) {
		return (
			<AuthLayout
				title="Two-factor authentication enabled"
				subtitle="Save these recovery codes somewhere secure. Each code can only be used once."
			>
				<Alert tone="success" className="mb-4">
					Your account is now protected with an authenticator app.
				</Alert>

				<div className="grid gap-2 sm:grid-cols-2">
					{recoveryCodes.map((recoveryCode) => (
						<code
							key={recoveryCode}
							className="block rounded-lg bg-ink-50 px-2 py-1.5 text-center text-sm"
						>
							{recoveryCode}
						</code>
					))}
				</div>

				<Button
					type="button"
					variant="secondary"
					className="mt-4 w-full"
					onClick={() => void navigator.clipboard.writeText(recoveryCodes.join("\n"))}
				>
					Copy recovery codes
				</Button>

				<label className="mt-5 flex items-start gap-2 text-sm font-medium text-ink-600">
					<input
						type="checkbox"
						className="mt-0.5"
						checked={savedCodes}
						onChange={(e) => setSavedCodes(e.target.checked)}
					/>
					I have saved my recovery codes.
				</label>

				<Button
					type="button"
					size="lg"
					className="mt-4 w-full"
					disabled={!savedCodes || !session}
					onClick={handleContinue}
				>
					Continue
				</Button>
			</AuthLayout>
		);
	}

	if (!sharedKey) {
		return (
			<AuthLayout
				title="Set up two-factor authentication"
				subtitle="You must register an authenticator app before accessing your account."
			>
				<p className="text-sm text-ink-500">
					We'll show you a QR code and a setup key for Google Authenticator,
					Microsoft Authenticator or any TOTP-compatible app.
				</p>

				{error && (
					<Alert tone="error" className="mt-4">
						{error}
					</Alert>
				)}

				<Button
					type="button"
					size="lg"
					className="mt-5 w-full"
					isLoading={isSaving}
					onClick={() => void handleSetup()}
				>
					{isSaving ? "Preparing..." : "Continue"}
				</Button>
			</AuthLayout>
		);
	}

	return (
		<AuthLayout
			title="Set up your authenticator"
			subtitle="Scan the QR code with your authenticator app, then enter the six-digit code it shows."
		>
			<p className="text-sm text-ink-500">
				Scan this QR code using Google Authenticator, Microsoft Authenticator, or
				another TOTP-compatible app.
			</p>

			{otpAuthUrl && qrCodeDataUrl && (
				<div className="mt-4 flex justify-center rounded-xl border border-ink-100 bg-white p-4">
					<img
						src={qrCodeDataUrl}
						alt="Authenticator setup QR code"
						width={220}
						height={220}
						className="h-auto w-48"
					/>
				</div>
			)}

			<div className="mt-4 rounded-xl bg-sand-50 p-4 text-sm text-ink-600">
				<p>
					Account name: <strong className="text-ink-900">{enrollmentEmail}</strong>
				</p>
				<p className="mt-2">
					Key: <code className="break-all">{sharedKey}</code>
				</p>
				<p className="mt-2">Key type: Time-based (TOTP)</p>
			</div>

			<form onSubmit={handleEnable} className="mt-5 space-y-4">
				<Field
					label="Six-digit authenticator code"
					htmlFor="authenticatorCode"
					hint="It refreshes every 30 seconds."
				>
					<Input
						id="authenticatorCode"
						type="text"
						inputMode="numeric"
						autoComplete="one-time-code"
						maxLength={6}
						value={code}
						onChange={(e) => setCode(e.target.value.replace(/\D/g, ""))}
						required
					/>
				</Field>

				{error && <Alert tone="error">{error}</Alert>}

				<Button type="submit" size="lg" isLoading={isSaving} className="w-full">
					{isSaving ? "Verifying..." : "Verify and enable"}
				</Button>
			</form>
		</AuthLayout>
	);
}
