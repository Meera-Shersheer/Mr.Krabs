import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { useAuth } from "./AuthContext";

export function SignUpPage() {
	const { register } = useAuth();

	const [fullName, setFullName] = useState("");
	const [email, setEmail] = useState("");
	const [password, setPassword] = useState("");
	const [confirmPassword, setConfirmPassword] = useState("");
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);

		if (!fullName.trim() || !email.trim() || !password || !confirmPassword) {
			setError("Please fill in all fields.");
			return;
		}

		if (!/^[^\s@]+@(?:[^.@\s]+\.)+[^.@\s]+$/.test(email.trim())) {
			setError("Enter a valid email address.");
			return;
		}

		if (password.length < 8) {
			setError("Password must be at least 8 characters.");
			return;
		}

		const hasLowercase = /[a-z]/.test(password);
		const hasUppercase = /[A-Z]/.test(password);
		const hasDigit = /\d/.test(password);
		const hasSpecialChar = /[!@#$%^&*()_+\-=\[\]{};':"\\|,.<>\/?]/.test(password);

		if (!hasLowercase) {
			setError("Password must contain at least one lowercase letter.");
			return;
		}

		if (!hasUppercase) {
			setError("Password must contain at least one uppercase letter.");
			return;
		}

		if (!hasDigit) {
			setError("Password must contain at least one number.");
			return;
		}

		if (!hasSpecialChar) {
			setError("Password must contain at least one non-alphanumeric (special) character.");
			return;
		}

		if (password !== confirmPassword) {
			setError("Passwords do not match.");
			return;
		}

		setIsSaving(true);
		try {
			await register({ fullName: fullName.trim(), email: email.trim(), password });
			// no redirect: once register succeeds, `user` is set and the app switches pages
		} catch (err) {
			setError(getFriendlyErrorMessage(err));
		} finally {
			setIsSaving(false);
		}
	};

	return (
		<form onSubmit={handleSubmit}>
			<h2>Sign up</h2>

			<div>
				<label htmlFor="fullName">Full name</label>
				<input
					id="fullName"
					type="text"
					autoComplete="name"
					value={fullName}
					onChange={(e) => setFullName(e.target.value)}
				/>
			</div>

			<div>
				<label htmlFor="email">Email</label>
				<input
					id="email"
					type="email"
					autoComplete="email"
					pattern="^[^\s@]+@(?:[^.@\s]+\.)+[^.@\s]+$"
					title="Enter a valid email address."
					value={email}
					onChange={(e) => setEmail(e.target.value)}
				/>
			</div>

			<div>
				<label htmlFor="password">Password</label>
				<input
					id="password"
					type="password"
					autoComplete="new-password"
					value={password}
					onChange={(e) => setPassword(e.target.value)}
				/>
			</div>

			<div>
				<label htmlFor="confirmPassword">Confirm password</label>
				<input
					id="confirmPassword"
					type="password"
					autoComplete="new-password"
					value={confirmPassword}
					onChange={(e) => setConfirmPassword(e.target.value)}
				/>
			</div>

			{error && <p style={{ color: "red" }}>{error}</p>}

			<button type="submit" disabled={isSaving}>
				{isSaving ? "Creating account..." : "Sign up"}
			</button>
		</form>
	);
}