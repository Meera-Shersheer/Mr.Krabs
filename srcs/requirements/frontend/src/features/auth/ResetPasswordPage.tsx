import { useState } from "react";
import { Link } from "react-router-dom";
import { AuthLayout } from "../../components/layout/AuthLayout";
import { Alert, Button, Field, Input, Textarea } from "../../components/ui/Primitives";
import { authService } from "./authService";

export function ResetPasswordPage() {
	const [email, setEmail] = useState("");
	const [token, setToken] = useState("");
	const [newPassword, setNewPassword] = useState("");
	const [confirmPassword, setConfirmPassword] = useState("");

	const [isSaving, setIsSaving] = useState(false);
	const [success, setSuccess] = useState<string | null>(null);
	const [error, setError] = useState<string | null>(null);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();

		setSuccess(null);
		setError(null);

		if (!email.trim() || !token.trim() || !newPassword || !confirmPassword) {
			setError("Please fill in all fields.");
			return;
		}

		if (newPassword !== confirmPassword) {
			setError("The passwords do not match.");
			return;
		}

		setIsSaving(true);

		try {
			const response = await authService.resetPassword({
				email: email.trim(),
				token: token.trim(),
				newPassword,
			});

			setSuccess(response.message);
			setToken("");
			setNewPassword("");
			setConfirmPassword("");
		} catch (err) {
			setError(err instanceof Error ? err.message : "Something went wrong.");
		} finally {
			setIsSaving(false);
		}
	};

	return (
		<AuthLayout
			title="Reset password"
			subtitle="Enter your email and the reset token from the email you received."
			footer={
				<Link to="/login">Back to login</Link>
			}
		>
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

				<Field label="Reset token" htmlFor="token">
					<Textarea
						id="token"
						value={token}
						onChange={(e) => setToken(e.target.value)}
						placeholder="Paste your reset token here"
						rows={4}
					/>
				</Field>

				<Field label="New password" htmlFor="newPassword">
					<Input
						id="newPassword"
						type="password"
						autoComplete="new-password"
						value={newPassword}
						onChange={(e) => setNewPassword(e.target.value)}
					/>
				</Field>

				<Field label="Confirm new password" htmlFor="confirmPassword">
					<Input
						id="confirmPassword"
						type="password"
						autoComplete="new-password"
						value={confirmPassword}
						onChange={(e) => setConfirmPassword(e.target.value)}
					/>
				</Field>

				{error && <Alert tone="error">{error}</Alert>}
				{success && <Alert tone="success">{success}</Alert>}

				<Button type="submit" size="lg" isLoading={isSaving} className="w-full">
					{isSaving ? "Resetting..." : "Reset password"}
				</Button>
			</form>
		</AuthLayout>
	);
}
