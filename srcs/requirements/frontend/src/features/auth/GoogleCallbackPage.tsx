
import { useCallback, useRef, useEffect, useState } from "react";
import type { FormEvent } from "react";
import { useNavigate, useSearchParams } from "react-router-dom";
import { ApiError } from "../../api/http";
import { useAuth } from "./useAuth";
import { authService } from "./authService";
import type { GoogleLoginDto } from "./types";

type CallbackStage = "loading" | "twoFactor" | "link" | "error";

export function GoogleCallbackPage() {
  const { completeExternalLogin, beginTwoFactorSetup } = useAuth();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();

  const oauth = searchParams.get("oauth");
  const autoCompletionStarted = useRef(false);

  const [isSaving, setIsSaving] = useState(false);

  const [linkPassword, setLinkPassword] = useState("");
  const [twoFactorCode, setTwoFactorCode] = useState("");
  const [recoveryCode, setRecoveryCode] = useState("");
  const [useRecoveryCode, setUseRecoveryCode] = useState(false);


  const [stage, setStage] = useState<CallbackStage>(() => {
    if (oauth === "error") return "error";
    if (oauth !== "google") return "error";
    return "loading";
  });

  const [error, setError] = useState<string | null>(() => {
    if (oauth === "error") {
      return "Google sign-in was cancelled or failed. Please try again.";
    }

    if (oauth !== "google") {
      return "Invalid Google authentication callback.";
    }

    return null;
  });

  const completeGoogle = useCallback(async (dto: GoogleLoginDto) => {
    try {
      const response = await authService.googleComplete(dto);

      if ("token" in response) {
        completeExternalLogin(response);
        navigate("/transactions", { replace: true });
        return;
      }

      if ("requiresTwoFactorSetup" in response) {
        beginTwoFactorSetup(response);
        navigate("/two-factor-setup", { replace: true });
        return;
      }

      if ("requiresAccountLink" in response) {
        setStage("link");
      }
    } catch (err) {
      if (err instanceof ApiError && err.status === 409) {
        setStage("link");
        return;
      }

      const submittedCredentials = Boolean(
        dto.password || dto.twoFactorCode || dto.recoveryCode
      );

      if ( err instanceof ApiError &&
        err.status === 401 &&
        err.message === "Invalid credentials." &&
        submittedCredentials) {
        // Keep the current form visible so the user can retry.
        setError(err.message);
        return;
      }

      setStage("error");
      setError( err instanceof Error ? err.message : "Google sign-in failed." );
    } finally {
      setIsSaving(false);
    }
  }, [beginTwoFactorSetup, completeExternalLogin, navigate]);

  // Complete Google authentication when the backend redirects here.
  useEffect(() => {
    if (oauth !== "google" || autoCompletionStarted.current) {
      return;
    }
  
    const timeoutId = window.setTimeout(() => {
      if (autoCompletionStarted.current) {
        return;
      }
    
      autoCompletionStarted.current = true;
      void completeGoogle({});
    }, 0);
  
    return () => {
      window.clearTimeout(timeoutId);
    };
  }, [oauth, completeGoogle]);

	const handleLinkSubmit = (e: FormEvent) => {
		e.preventDefault();

		if (!linkPassword.trim()) {
			setError("Please enter your existing account password.");
			return;
		}
		setError(null);
    setIsSaving(true);
    void completeGoogle({ password: linkPassword });
	};

  const handleTwoFactorSubmit = (e: FormEvent) => {
    e.preventDefault();

    const code = useRecoveryCode
      ? recoveryCode.trim()
      : twoFactorCode.trim();

    if (!code) {
      setError( useRecoveryCode
          ? "Please enter your recovery code."
          : "Please enter your authenticator code.");
      return;
    }
    setError(null);
    setIsSaving(true);

    void completeGoogle({
      ...(linkPassword ? { password: linkPassword } : {}),
      ...(useRecoveryCode ? { recoveryCode: code } : { twoFactorCode: code }),});
  };

  if (stage === "loading") {
    return <p>Completing Google sign-in...</p>;
	}

  if (stage === "error") {
    return (
      <div>
        <h2>Google sign-in failed</h2>
        <p style={{ color: "red" }}>{error}</p>
        <button type="button" onClick={() => navigate("/login", { replace: true })}>
          Back to login
        </button>
      </div>
    );
  }

  if (stage === "link") {
    return (
      <form onSubmit={handleLinkSubmit}>
        <h2>Link your existing account</h2>
        <p>
          An account with this Google email already exists.
          Enter your existing account password to link it.
        </p>

        <div>
          <label htmlFor="linkPassword">Account password</label>
          <input
            id="linkPassword"
            type="password"
            autoComplete="current-password"
            value={linkPassword}
            onChange={(e) => setLinkPassword(e.target.value)}
          />
        </div>

        {error && <p style={{ color: "red" }}>{error}</p>}

        <button type="submit" disabled={isSaving}>
          {isSaving ? "Please wait..." : "Link account"}
        </button>
      </form>
    );
  }

  return (
    <form onSubmit={handleTwoFactorSubmit}>
      <h2>Two-factor authentication</h2>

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

      <button type="button"
        onClick={() => {
          setUseRecoveryCode(!useRecoveryCode);
          setTwoFactorCode("");
          setRecoveryCode("");
          setError(null);
        }} >
        {useRecoveryCode
          ? "Use authenticator code instead"
          : "Use a recovery code instead"}
      </button>

      {error && <p style={{ color: "red" }}>{error}</p>}

      <button type="submit" disabled={isSaving}>
        {isSaving ? "Verifying..." : "Verify and log in"}
      </button>
    </form>
  );
}
