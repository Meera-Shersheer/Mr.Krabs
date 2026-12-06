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

