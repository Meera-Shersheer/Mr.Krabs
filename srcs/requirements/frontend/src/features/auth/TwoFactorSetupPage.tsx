
import { useState } from "react";
import { Link } from "react-router-dom";
import { QRCodeSVG } from "qrcode.react";
import { useAuth } from "./useAuth";
import { authService } from "./authService";

const ISSUER = "Mr. Krabs";

export function TwoFactorSetupPage() {
  const { user } = useAuth();

  const [password, setPassword] = useState("");
  const [sharedKey, setSharedKey] = useState("");
  const [code, setCode] = useState("");
  const [recoveryCodes, setRecoveryCodes] = useState<string[]>([]);

  const [isSaving, setIsSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [savedCodes, setSavedCodes] = useState(false);

  const accountName = user?.email ?? "";

  const otpAuthUrl = sharedKey ? `otpauth://totp/${encodeURIComponent(
        `${ISSUER}:${accountName}` )}?${new URLSearchParams({
        secret: sharedKey,  issuer: ISSUER,
        algorithm: "SHA1", digits: "6", period: "30", }).toString()}` : "";

  const handleSetup = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);

    if (!password) {
      setError("Please enter your password.");
      return;
    }

    setIsSaving(true);

    try {
      const response = await authService.setupTwoFactor({ password });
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
    setError(null);

    if (!/^\d{6}$/.test(code)) {
      setError("Enter a valid six-digit authenticator code.");
      return;
    }

    setIsSaving(true);

    try {
      const response = await authService.enableTwoFactor({
        password, twoFactorCode: code,});

      setRecoveryCodes(response.recoveryCodes);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Could not verify the authenticator code."
      );
    } finally {
      setIsSaving(false);
    }
  };

  if (recoveryCodes.length > 0) {
    return (
      <section>
        <h2>Two-factor authentication enabled</h2>

        <p>
          Save these recovery codes somewhere secure. Each code can
          only be used once if you lose access to your authenticator.
        </p>

        <ul>
          {recoveryCodes.map((recoveryCode) => (
            <li key={recoveryCode}>
              <code>{recoveryCode}</code>
            </li> ))}
        </ul>

        <button
          type="button"
          onClick={() =>
            navigator.clipboard.writeText(recoveryCodes.join("\n"))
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

        <Link
          to="/transactions"
          onClick={(e) => {
            if (!savedCodes) e.preventDefault();
          }}
          aria-disabled={!savedCodes}
        >
          Continue
        </Link>
      </section>
    );
  }

  if (!sharedKey) {
    return (
      <section>
        <h2>Set up two-factor authentication</h2>

        <p>
          Enter your account password to begin setting up your
          authenticator app.
        </p>

        <form onSubmit={handleSetup}>
          <label htmlFor="setupPassword">Password</label>
          <input
            id="setupPassword"
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
          />

          {error && <p role="alert">{error}</p>}

          <button type="submit" disabled={isSaving}>
            {isSaving ? "Preparing..." : "Continue"}
          </button>
        </form>
      </section>
    );
  }

  return (
    <section>
      <h2>Scan the QR code</h2>

      <p>
        Open your authenticator app and scan this QR code to add
        your Financial Tracker account.
      </p>

      <QRCodeSVG value={otpAuthUrl} size={220} />

      <p>Can't scan the QR code? Enter this key manually:</p>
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
