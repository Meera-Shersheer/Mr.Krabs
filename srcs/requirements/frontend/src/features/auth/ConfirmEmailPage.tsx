
import { useState } from "react";
import { Link } from "react-router-dom";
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
      const response = await authService.confirmEmail(
        userId.trim(),
        token.trim()
      );

      setSuccess(response.message);
    }
	catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Email confirmation failed. Please try again."
      );
    }
	finally {
      setIsSaving(false);
    }
  };

  return (
    <div>
      {success ? (
        <>
          <h2>Email confirmed</h2>
          <p>{success}</p>
          <Link to="/login">Go to login</Link>
        </>
      ) : (
        <>
          <h2>Confirm your email</h2>
          <p>
            Enter the user ID and confirmation token provided in your
            confirmation email.
          </p>

          <form onSubmit={handleSubmit}>
            <div>
              <label htmlFor="userId">User ID</label>
              <input
                id="userId"
                type="text"
                value={userId}
                onChange={(e) => setUserId(e.target.value)}
              />
            </div>

            <div>
              <label htmlFor="token">Confirmation token</label>
              <textarea
                id="token"
                value={token}
                onChange={(e) => setToken(e.target.value)}
                rows={4}
              />
            </div>

            {error && <p style={{ color: "red" }}>{error}</p>}

            <button type="submit" disabled={isSaving}>
              {isSaving ? "Confirming..." : "Confirm email"}
            </button>
          </form>
        </>
      )}
    </div>
  );
}
