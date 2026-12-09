
import { useState } from "react";
import { QRCodeSVG } from "qrcode.react";
import { useNavigate } from "react-router-dom";
import { useAuth } from "./useAuth";
import { authService } from "./authService";
import type { AuthResponse } from "./types";

const ISSUER = "Mr. Krabs";

export function TwoFactorSetupPage() {
  const {
    enrollmentToken,
    enrollmentEmail,
    completeExternalLogin,
    clearTwoFactorSetup,
  } = useAuth();

  const navigate = useNavigate();

  const [sharedKey, setSharedKey] = useState("");
  const [code, setCode] = useState("");
  const [recoveryCodes, setRecoveryCodes] = useState<string[]>([]);
  const [session, setSession] = useState<AuthResponse | null>(null);

  const [isSaving, setIsSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [savedCodes, setSavedCodes] = useState(false);

  const otpAuthUrl = sharedKey
    ? `otpauth://totp/${encodeURIComponent(
        `${ISSUER}:${enrollmentEmail ?? ""}`
      )}?${new URLSearchParams({
        secret: sharedKey,
        issuer: ISSUER,
        algorithm: "SHA1",
        digits: "6",
        period: "30",
      }).toString()}`
    : "";

  const handleSetup = async () => {
    if (!enrollmentToken) {
      setError("Your enrollment session has expired. Please log in again.");
      return;
    }

    setError(null);
    setIsSaving(true);

    try {
      const response = await authService.setupTwoFactor(enrollmentToken);
      setSharedKey(response.sharedKey);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Could not start 2FA setup."
      );
    } finally {
      setIsSaving(false);
    }
  };

  const handleEnable = async (e: React.FormEvent) => {
    e.preventDefault();

    if (!/^\d{6}$/.test(code)) {
      setError("Enter a valid six-digit authenticator code.");
      return;
    }

    if (!enrollmentToken) {
      setError("Your enrollment session has expired. Please log in again.");
      return;
    }

    setError(null);
    setIsSaving(true);

    try {
      const response = await authService.enableTwoFactor(
        enrollmentToken,
        { twoFactorCode: code }
      );

      setRecoveryCodes(response.recoveryCodes);
      setSession(response.session);
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Could not verify the authenticator code."
      );
    } finally {
      setIsSaving(false);
    }
  };

  const handleContinue = () => {
    if (!savedCodes || !session) return;

    completeExternalLogin(session);
    clearTwoFactorSetup();
    navigate("/transactions", { replace: true });
  };

  if (recoveryCodes.length > 0) {
    return (
      <section>
        <h2>Two-factor authentication enabled</h2>

        <p>
          Save these recovery codes somewhere secure. Each code can
          only be used once.
        </p>

        <ul>
          {recoveryCodes.map((recoveryCode) => (
            <li key={recoveryCode}>
              <code>{recoveryCode}</code>
            </li>
          ))}
        </ul>

        <button
          type="button"
          onClick={() =>
            void navigator.clipboard.writeText(recoveryCodes.join("\n"))
          }
        >
          Copy recovery codes
        </button>

        <p>
          <label>
            <input
              type="checkbox"
              checked={savedCodes}
              onChange={(e) => setSavedCodes(e.target.checked)}
            />
            I have saved my recovery codes.
          </label>
        </p>

        <button
          type="button"
          disabled={!savedCodes || !session}
          onClick={handleContinue}
        >
          Continue
        </button>
      </section>
    );
  }

  if (!sharedKey) {
    return (
      <section>
        <h2>Set up two-factor authentication</h2>

        <p>
          You must register an authenticator app before accessing
          your account.
        </p>

        {error && <p role="alert">{error}</p>}

        <button
          type="button"
          onClick={() => void handleSetup()}
          disabled={isSaving}
        >
          {isSaving ? "Preparing..." : "Continue"}
        </button>
      </section>
    );
  }

  return (
    <section>
      <h2>Scan the QR code</h2>

      <p>
        Open your authenticator app and scan this QR code.
      </p>

      <QRCodeSVG value={otpAuthUrl} size={220} />

      <p>Can't scan? Enter this key manually:</p>
      <code>{sharedKey}</code>

      <form onSubmit={handleEnable}>
        <label htmlFor="authenticatorCode">
          Six-digit authenticator code
        </label>

        <input
          id="authenticatorCode"
          type="text"
          inputMode="numeric"
          autoComplete="one-time-code"
          maxLength={6}
          value={code}
          onChange={(e) =>
            setCode(e.target.value.replace(/\D/g, ""))
          }
          required
        />

        {error && <p role="alert">{error}</p>}

        <button type="submit" disabled={isSaving}>
          {isSaving ? "Verifying..." : "Verify and enable"}
        </button>
      </form>
    </section>
  );
}
