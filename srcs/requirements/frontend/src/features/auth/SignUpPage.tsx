import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";

import { Link } from "react-router-dom";
import { useAuth } from "./useAuth";
import { authService } from "./authService";
import { ApiError } from "../../api/http";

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
        setError( "Your account was created, but we couldn't send the confirmation email. Please request another confirmation email." );
      } else if (err instanceof ApiError && err.status === 400) {
        const validationMessages = Object.values( err.fieldErrors ?? {} ).flat();
        const isDuplicateUsername = validationMessages.some((message) =>
          /already taken|already exists/i.test(message)
        );

        if (isDuplicateUsername) {
          setError( "This email is already registered. Please log in or use a different email address." );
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
      setError(err instanceof Error ? err.message
          : "Unable to resend confirmation email. Please try again." );
    } finally {
      setIsResending(false);
    }
  };

  if (accountCreated) {
    return (
      <div>
        <h2>Account created</h2>

        {success && <p>{success}</p>}

        <p>
          We've created an account for <strong>{email}</strong>.
          Please confirm your email before logging in.
        </p>

        <p>
          Didn't receive the email? You can request another confirmation
          message below.
        </p>

        <button
          type="button"
          onClick={handleResendConfirmation}
          disabled={isResending}
        >
          {isResending ? "Sending..." : "Resend confirmation email"}
        </button>

        {resendMessage && <p>{resendMessage}</p>}

        {error && <p style={{ color: "red" }}>{error}</p>}

        <p>
          Already confirmed your email? <Link to="/login">Log in</Link>
        </p>
      </div>
    );
  }

  return (
    <>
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

      <p>
        Already have an account? <Link to="/login">Log in</Link>
      </p>
    </>
  );
}
