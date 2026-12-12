import { useState } from "react";
import { Link } from "react-router-dom";
import { AuthLayout } from "../../components/layout/AuthLayout";
import { Alert, Button, Field, Input, Textarea } from "../../components/ui/Primitives";
import { authService } from "./authService";

export function ConfirmEmailPage() {
	const [userId, setUserId] = useState("");
	const [token, setToken] = useState("");
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);
	const [success, setSuccess] = useState<string | null>(null);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);
		setSuccess(null);

		if (!userId.trim() || !token.trim()) {
			setError("Please enter both your user ID and confirmation token.");
			return;
		}

		setIsSaving(true);

		try {
			const response = await authService.confirmEmail(userId.trim(), token.trim());
			setSuccess(response.message);
		} catch (err) {
			setError(
				err instanceof Error
					? err.message
					: "Email confirmation failed. Please try again."
			);
		} finally {
			setIsSaving(false);
		}
	};

	if (success) {
		return (
			<AuthLayout
				title="Email confirmed"
				subtitle="Your account is ready — welcome aboard."
			>
				<Alert tone="success">{success}</Alert>
				<Button
					type="button"
					size="lg"
					className="mt-5 w-full"
					onClick={() => {
						window.location.href = "/login";
					}}
				>
					Go to login
				</Button>
				<p className="mt-4 text-center text-sm">
					<Link to="/login">Back to login</Link>
				</p>
			</AuthLayout>
		);
	}

	return (
		<AuthLayout
			title="Confirm your email"
			subtitle="Enter the user ID and confirmation token from your confirmation email."
		>
			<form onSubmit={handleSubmit} className="space-y-4">
				<Field label="User ID" htmlFor="userId">
					<Input
						id="userId"
						type="text"
						value={userId}
						onChange={(e) => setUserId(e.target.value)}
					/>
				</Field>

				<Field label="Confirmation token" htmlFor="token">
					<Textarea
						id="token"
						value={token}
						onChange={(e) => setToken(e.target.value)}
						rows={4}
					/>
				</Field>

				{error && <Alert tone="error">{error}</Alert>}

				<Button type="submit" size="lg" isLoading={isSaving} className="w-full">
					{isSaving ? "Confirming..." : "Confirm email"}
				</Button>
			</form>

			<p className="mt-5 text-center text-sm">
				<Link to="/login">Back to login</Link>
			</p>
		</AuthLayout>
	);
}
