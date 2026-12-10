# JWT signing key

The backend requires an issuer, audience, and a secret key of at least 32 UTF-8 bytes for HS256. For local development, generate a random key and store it with .NET user-secrets (do not commit it):

```bash
openssl rand -base64 32
dotnet user-secrets set 'Jwt:Key' '<generated key>'
dotnet user-secrets set 'Jwt:Issuer' 'FinancialTracker'
dotnet user-secrets set 'Jwt:Audience' 'FinancialTracker'
```

For Docker Compose, add the same settings to `srcs/.env` using the `Jwt__Key`, `Jwt__Issuer`, and `Jwt__Audience` environment variable names. Use a distinct random key for each environment.

### Google sign-in for Swagger

In Google Cloud, add `http://localhost:5231/api/auth/google/callback` to the authorized redirect URIs of the **Web application** OAuth client. The callback is where Google returns the result. The completion path is where our backend sends the browser after handling that result. [Google redirect URI rules](https://developers.google.com/identity/protocols/oauth2/web-server)

```bash
dotnet user-secrets set 'Authentication:Google:ClientId' '<Google client ID>'
dotnet user-secrets set 'Authentication:Google:ClientSecret' "<FT_GOOGLE_SECRET>"

dotnet user-secrets set 'Authentication:Google:PublicOrigin' 'http://localhost:5231'
dotnet user-secrets set 'Authentication:Google:CompletionPath' '/swagger/index.html'
```

To test, open `http://localhost:5231/api/auth/google` in the browser. When you return to Swagger, call `POST /api/auth/google/complete` with `{}` in the same browser.

### Brevo and the confirmation email

In Brevo, verify the address I want to send **from**, find the SMTP login, and create an **SMTP key**. The SMTP login goes in `Email:Username`. The key goes in `Email:Password`. The verified sender address goes in `Email:FromAddress`. [Brevo SMTP setup](https://help.brevo.com/hc/en-us/articles/7924908994450-Send-transactional-emails-using-Brevo-SMTP)

```bash
dotnet user-secrets set 'Email:SmtpHost' 'smtp-relay.brevo.com'
dotnet user-secrets set 'Email:SmtpPort' '587'
dotnet user-secrets set 'Email:FromAddress' '<verified sender address>'
dotnet user-secrets set 'Email:FromName' 'Financial Tracker'
dotnet user-secrets set 'Email:Username' '<Brevo SMTP login>'
dotnet user-secrets set 'Email:Password' "<FT_BREVO_KEY>"

dotnet user-secrets set 'Email:PublicOrigin' 'http://localhost:5231'
```

**Where does the email go?** The link opens a **backend page** at `/api/auth/confirm-email`. Clicking the button confirms the account and shows a success message on that page. Even if the link starts with the frontend’s public address, the `/api` proxy sends it to the backend.

Once the settings are in place, start the backend. Apply migrations first if the database is new or behind.

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet ef database update
dotnet run --launch-profile http
```

Open [Swagger](http://localhost:5231/swagger/index.html). Use `resend-confirmation` if the test account already exists and is still unconfirmed. If no email arrives, check the backend terminal and Brevo’s **Transactional Logs**. Open local confirmation links on the machine running the backend.

### When the frontend is connected

If Vite runs on `localhost:5173`, have it proxy `/api` to `http://localhost:5231`. Add `http://localhost:5173/api/auth/google/callback` in Google Cloud. Use `http://localhost:5173` for both public origins and set the Google completion path to the actual frontend login route, such as `/login`. The frontend opens `/api/auth/google`, then calls `/api/auth/google/complete` after the browser comes back.

## Frontend auth flow

For local development, use `/api/auth` through the Vite proxy described above. This keeps the browser on the same origin as the app. If you call the backend directly from another origin, use `credentials: "include"` and make sure that origin is allowed by the backend CORS policy. Use `localhost` consistently across the app and API.

### Log in and complete 2FA

Send `{ "email": "...", "password": "..." }` to `POST /api/auth/login`. The account needs a confirmed email. Check the response status before deciding what to show:

| Response | What the frontend does |
| --- | --- |
| `202` with `requiresTwoFactorSetup` and `enrollmentToken` | Show the authenticator setup screen. Send the `enrollmentToken` in the Bearer header on the two setup requests below. |
| `202` with `requiresTwoFactor` | Ask for the current authenticator code. Repeat login with the email, password, and `twoFactorCode`. If the user chooses a recovery code, send `recoveryCode` instead. |
| `200` with `token` and `roles` | The session is ready. Keep `token` in memory and use it as `Authorization: Bearer <access token>` on protected requests. The browser handles the refresh cookie. |

For first-time setup:

1. Send `POST /api/auth/2fa/setup` with body `{}` and `Authorization: Bearer <enrollmentToken>`. Use the returned `sharedKey` to set up a time-based authenticator.
2. Send `POST /api/auth/2fa/enable` with the same Bearer header and body `{ "twoFactorCode": "123456" }`, using the actual current code as a string. On `200`, show `recoveryCodes` so the user can save them. The normal auth response is nested under `session`, so use `session.token` for protected requests and `session.roles` for the roles.
3. Enabling 2FA already creates a session and sets the refresh cookie. If enrollment expires before enable succeeds, log in again to get a fresh enrollment token.

Send login and enable with `credentials: "include"` so the browser can accept the cookie even when the API is called across origins. Keep the enrollment token in memory while setting up 2FA. This branch requires 2FA for a session and currently has no disable endpoint.

### Refresh and logout

Both routes use the cookie and the `X-CSRF-Protection: 1` header. They accept an empty body and work without an access JWT.

```js
const cookieRequest = {
  method: "POST",
  credentials: "include",
  headers: { "X-CSRF-Protection": "1" }
};

const refreshResponse = await fetch("/api/auth/refresh", cookieRequest);
// On 200, read the new access JWT from (await refreshResponse.json()).token.
```

- **Refresh after a `401`.** If a protected request fails because the access token expired, call refresh. On `200`, replace the in-memory access token and retry the protected request once. Let simultaneous failures share one refresh request because each successful refresh replaces the cookie. If refresh returns `401`, clear local session state and show login. A `403` from refresh means the required header is missing or incorrect.
- **Restore a session after a page reload.** The access token in memory is gone. Call refresh once to see if the browser still has a valid session.
- **Log out.** Call `fetch("/api/auth/logout", cookieRequest)`. On `204`, clear the in-memory token and user state. There is no JSON body to parse. The backend revokes the matching refresh credential and clears its cookie. A previously issued access JWT can still be accepted until it expires.

### Why the refresh token is in an HttpOnly cookie

The refresh token lasts longer than the access JWT. The backend sets it as `__Secure-ft-refresh` with `HttpOnly`, `Secure`, `SameSite=Strict`, and a `/api` path. The browser stores and sends it automatically. JavaScript cannot read the cookie, so injected script cannot copy the refresh token from browser storage. Injected script can still make requests as the user while running on the page, so the cookie reduces token theft risk and does not fix XSS by itself.

`SameSite=Strict` limits cross-site cookie use. Refresh and logout also require a custom header, so a cross-origin JavaScript request must pass the backend's CORS preflight. Use HTTPS outside local development.

### Quick Swagger check

1. With 2FA enabled, log in using your password and current authenticator code. Expect `200`. In DevTools **Network**, the login response should show `Set-Cookie` for `__Secure-ft-refresh`.
2. To test expiry quickly, temporarily set `Jwt:AccessTokenValidityInMinutes` to `1` in local `appsettings.json`. Restart with `dotnet run` and log in again. Paste the new access JWT into Swagger **Authorize**. A protected endpoint should work at first and return `401` after about seven minutes with the default five-minute clock tolerance.
3. Clear Swagger's Bearer authorization and call refresh with `X-CSRF-Protection` set to `1`. Expect `200`, a new access JWT, and a replacement cookie. Authorize with the new JWT and retry the protected endpoint.
4. Call logout with the same header and expect `204`. A following refresh should return `401`. Restore your usual access-token lifetime when done.

The default lifetimes are `Jwt:AccessTokenValidityInMinutes` = `30`, `Jwt:RefreshTokenValidityInDays` = `7`, and `Jwt:TwoFactorEnrollmentTokenValidityInMinutes` = `10`. Keep real secrets in User Secrets or environment variables.
