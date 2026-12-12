import { useState } from "react";
import { Link } from "react-router-dom";
import { AuthLayout } from "../../components/layout/AuthLayout";
import { Alert, Button, Field, Input } from "../../components/ui/Primitives";
import { authService } from "./authService";

export function ForgotPasswordPage() {
	const [email, setEmail] = useState("");
	const [isSaving, setIsSaving] = useState(false);
	const [message, setMessage] = useState<string | null>(null);
	const [error, setError] = useState<string | null>(null);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();

		setMessage(null);
		setError(null);

		if (!email.trim()) {
			setError("Please enter your email address.");
			return;
		}

		setIsSaving(true);

		try {
			const response = await authService.forgotPassword({
				email: email.trim(),
			});

			setMessage(response.message);
		} catch (err) {
			setError(err instanceof Error ? err.message : "Something went wrong.");
		} finally {
			setIsSaving(false);
		}
	};

	return (
		<AuthLayout
			title="Forgot password?"
			subtitle="We'll send reset instructions to the email on your account."
			footer={
				<>
					Remembered your password? <Link to="/login">Log in</Link>
				</>
			}
		>
			<p className="mb-5 text-sm text-ink-500">
				Enter the email address associated with your account. If your account is
				eligible, you'll receive a password reset token by email.
			</p>

			<form onSubmit={handleSubmit} className="space-y-4">
				<Field label="Email" htmlFor="email">
					<Input
						id="email"
						type="email"
						autoComplete="email"
						value={email}
						onChange={(e) => setEmail(e.target.value)}
					/>
				</Field>

				{message && <Alert tone="success">{message}</Alert>}
				{error && <Alert tone="error">{error}</Alert>}

				<Button type="submit" size="lg" isLoading={isSaving} className="w-full">
					{isSaving ? "Sending..." : "Send reset instructions"}
				</Button>
			</form>

			<p className="mt-5 text-center text-sm">
				<Link to="/reset-password">Already have a reset token?</Link>
			</p>
		</AuthLayout>
	);
}
