
import { useState } from "react";
import { Link } from "react-router-dom";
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
      setError(
        err instanceof Error ? err.message : "Something went wrong."
      );
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <>
      <form onSubmit={handleSubmit}>
        <h2>Forgot password?</h2>

        <p>
          Enter the email address associated with your account.
          If your account is eligible, you'll receive a password
          reset token by email.
        </p>

        <div>
          <label htmlFor="email">Email</label>
          <input
            id="email"
            type="email"
            autoComplete="email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
          />
        </div>

        {message && <p>{message}</p>}
        {error && <p style={{ color: "red" }}>{error}</p>}

        <button type="submit" disabled={isSaving}>
          {isSaving ? "Sending..." : "Send reset instructions"}
        </button>
      </form>

      <p>
        Remembered your password? <Link to="/login">Log in</Link>
      </p>

      <p>
        <Link to="/reset-password">Already have a reset token?</Link>
      </p>
    </>
  );
}
