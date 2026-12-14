import { useState } from "react";
import { Link } from "react-router-dom";
import { API_BASE_URL, ApiError, getFriendlyErrorMessage,} from "../../api/http";
import { AuthLayout } from "../../components/layout/AuthLayout";
import { Alert, Button, Field, Input } from "../../components/ui/Primitives";
import { useAuth } from "./useAuth";
import { authService } from "./authService";

export function SignUpPage() {
	const { register } = useAuth();

	const [fullName, setFullName] = useState("");
	const [email, setEmail] = useState("");
	const [password, setPassword] = useState("");
	const [confirmPassword, setConfirmPassword] = useState("");

	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);
	const [success, setSuccess] = useState<string | null>(null);

	const [accountCreated, setAccountCreated] = useState(false);
	const [isResending, setIsResending] = useState(false);
	const [resendMessage, setResendMessage] = useState<string | null>(null);

	const handleGoogleSignIn = () => {
	    const apiBaseUrl = API_BASE_URL.replace(/\/$/, "");
	    window.location.assign(`${apiBaseUrl}/auth/google`);
	};

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();

		setError(null);
		setSuccess(null);

		if (!fullName.trim() || !email.trim() || !password || !confirmPassword) {
			setError("Please fill in all fields.");
			return;
		}

		if (password.length < 8 || password.length > 100) {
			setError("Password must be between 8 and 100 characters.");
			return;
		}

		if (!/[a-z]/.test(password)) {
			setError("Password must contain at least one lowercase letter.");
			return;
		}

		if (!/[A-Z]/.test(password)) {
			setError("Password must contain at least one uppercase letter.");
			return;
		}

		if (!/[0-9]/.test(password)) {
			setError("Password must contain at least one digit.");
			return;
		}

		if (!/[^a-zA-Z0-9]/.test(password)) {
			setError("Password must contain at least one special character.");
			return;
		}

		if (password.length < 8) {
			setError("Password must be at least 8 characters.");
			return;
		}

		setIsSaving(true);

		try {
			const message = await register({
				fullName: fullName.trim(),
				email: email.trim(),
				password,
			});

			setSuccess(message);
			setAccountCreated(true);
		} catch (err) {
			if (err instanceof ApiError && err.status === 503) {
				setAccountCreated(true);
				setError(
					"Your account was created, but we couldn't send the confirmation email. Please request another confirmation email."
				);
			} else if (err instanceof ApiError && err.status === 400) {
				const validationMessages = Object.values(err.fieldErrors ?? {}).flat();
				const isDuplicateUsername = validationMessages.some((message) =>
					/already taken|already exists/i.test(message)
				);

				if (isDuplicateUsername) {
					setError(
						"This email is already registered. Please log in or use a different email address."
					);
				} else if (validationMessages.length > 0) {
					setError(validationMessages.join(" "));
				} else {
					setError(err.message);
				}
			} else {
				setError(getFriendlyErrorMessage(err));
			}
		} finally {
			setIsSaving(false);
		}
	};

	const handleResendConfirmation = async () => {
		setIsResending(true);
		setResendMessage(null);
		setError(null);

		try {
			const response = await authService.resendConfirmation(email.trim());
			setResendMessage(response.message);
		} catch (err) {
			setError(
				err instanceof Error
					? err.message
					: "Unable to resend confirmation email. Please try again."
			);
		} finally {
			setIsResending(false);
		}
	};

	if (accountCreated) {
		return (
			<AuthLayout
				title="Account created"
				subtitle="One more step before you can start tracking."
			>
				{success && (
					<Alert tone="success" className="mb-4">
						{success}
					</Alert>
				)}

				<p className="text-sm text-ink-600">
					We've created an account for{" "}
					<strong className="text-ink-900">{email}</strong>. Please confirm your
					email before logging in.
				</p>

				<p className="mt-3 text-sm text-ink-500">
					Didn't receive the email? You can request another confirmation message
					below.
				</p>

				<Button
					type="button"
					className="mt-5 w-full"
					isLoading={isResending}
					onClick={handleResendConfirmation}
				>
					{isResending ? "Sending..." : "Resend confirmation email"}
				</Button>

				{resendMessage && (
					<Alert tone="success" className="mt-4">
						{resendMessage}
					</Alert>
				)}

				{error && (
					<Alert tone="error" className="mt-4">
						{error}
					</Alert>
				)}

				<p className="mt-6 text-center text-sm">
					<Link to="/login">Back to login</Link>
				</p>
			</AuthLayout>
		);
	}

	return (
		<AuthLayout
			title="Create your account"
			subtitle="Start tracking every coin with Mr. Krab$."
			footer={
				<>
					Already have an account? <Link to="/login">Log in</Link>
				</>
			}
		>
			{error && (
				<Alert tone="error" className="mb-4">
					{error}
				</Alert>
			)}

			<form onSubmit={handleSubmit} className="space-y-4">
				<Field label="Full name" htmlFor="fullName">
					<Input
						id="fullName"
						type="text"
						autoComplete="name"
						value={fullName}
						onChange={(e) => setFullName(e.target.value)}
					/>
				</Field>

				<Field label="Email" htmlFor="email">
					<Input
						id="email"
						type="email"
						autoComplete="email"
						value={email}
						onChange={(e) => setEmail(e.target.value)}
					/>
				</Field>

				<Field
					label="Password"
					htmlFor="password"
					hint="At least 8 characters with upper and lower case letters, a number and a symbol."
				>
					<Input
						id="password"
						type="password"
						autoComplete="new-password"
						value={password}
						onChange={(e) => setPassword(e.target.value)}
					/>
				</Field>

				<Field label="Confirm password" htmlFor="confirmPassword">
					<Input
						id="confirmPassword"
						type="password"
						autoComplete="new-password"
						value={confirmPassword}
						onChange={(e) => setConfirmPassword(e.target.value)}
					/>
				</Field>

				<Button type="submit" size="lg" isLoading={isSaving} className="w-full">
					{isSaving ? "Creating account..." : "Sign up"}
				</Button>
			</form>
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
		</AuthLayout>
	);
}
