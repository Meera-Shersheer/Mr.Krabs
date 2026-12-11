import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";

import { Link, useNavigate } from "react-router-dom";
import { useAuth } from "./useAuth";

export function LoginPage() {
  const { login, beginTwoFactorSetup } = useAuth();
  const navigate = useNavigate();

	const [email, setEmail] = useState("");
	const [password, setPassword] = useState("");
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);

  const [requiresTwoFactor, setRequiresTwoFactor] = useState(false);
  const [twoFactorCode, setTwoFactorCode] = useState("");
  const [recoveryCode, setRecoveryCode] = useState("");
  const [useRecoveryCode, setUseRecoveryCode] = useState(false);



  const handleGoogleSignIn = () => {
    window.location.href = `${import.meta.env.VITE_API_URL}/auth/google`;
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);

		if (!email.trim() || !password) {
			setError("Please enter your email and password.");
			return;
		}

    if (requiresTwoFactor) {
      const code = useRecoveryCode ? recoveryCode.trim() : twoFactorCode.trim();

      if (!code) {
        setError(
          useRecoveryCode
            ? "Please enter your recovery code."
            : "Please enter your authenticator code."
        );
        return;
      }
    }

    setIsSaving(true);

    try {
      const response = await login({email: email.trim(), password,
        ...(requiresTwoFactor ? useRecoveryCode
            ? { recoveryCode: recoveryCode.trim() }
            : { twoFactorCode: twoFactorCode.trim() }
          : {}),
      });

      if ("requiresTwoFactorSetup" in response)
        {
          beginTwoFactorSetup(response);
          navigate("/two-factor-setup");
        }
      else if ("requiresTwoFactor" in response)
      {
        setRequiresTwoFactor(true);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : "Something went wrong");
    } finally {
      setIsSaving(false);
    }
  };


return (
  <>
    <form onSubmit={handleSubmit}>
      <h2>Log in</h2>

      {!requiresTwoFactor && (
        <>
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
              autoComplete="current-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
            />
          </div>
        </>
      )}

      {requiresTwoFactor && (
        <>
          <h3>Two-factor authentication</h3>

          {useRecoveryCode ? (
            <div>
              <label htmlFor="recoveryCode">Recovery code</label>
              <input
                id="recoveryCode"
                type="text"
                autoComplete="off"
                value={recoveryCode}
                onChange={(e) => setRecoveryCode(e.target.value)}
              />
            </div>
          ) : (
            <div>
              <label htmlFor="twoFactorCode">Authenticator code</label>
              <input
                id="twoFactorCode"
                type="text"
                inputMode="numeric"
                autoComplete="one-time-code"
                maxLength={6}
                value={twoFactorCode}
                onChange={(e) => setTwoFactorCode(e.target.value)}
              />
            </div>
          )}

          <button
            type="button"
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
          </button>
        </>
      )}

			<div>
				<label htmlFor="password">Password</label>
				<input
					id="password"
					type="password"
					autoComplete="current-password"
					value={password}
					onChange={(e) => setPassword(e.target.value)}
				/>
			</div>

      <button type="submit" disabled={isSaving}>
        {isSaving
          ? "Please wait..."
          : requiresTwoFactor
            ? "Verify and log in"
            : "Log in"}
      </button>

      {requiresTwoFactor && (
        <button
          type="button"
          onClick={() => {
            setRequiresTwoFactor(false);
            setTwoFactorCode("");
            setRecoveryCode("");
            setUseRecoveryCode(false);
            setError(null);
          }}
        >
          Back to login
        </button>
      )}
    </form>
    {!requiresTwoFactor && (
      <>
        <div>
          <span>Or</span>
        </div>

        <button type="button" onClick={handleGoogleSignIn}>
          Continue with Google
        </button>
      </>
    )}

    <p>
      Don't have an account? <Link to="/signup">Sign up</Link>
    </p>

    <p>
      <Link to="/forgot-password">Forgot your password?</Link>
    </p>
  </>
);}
