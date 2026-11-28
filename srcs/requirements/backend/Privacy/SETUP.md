# Financial Export Setup

## Local testing

Use a disposable SQL Server database for testing. Set `ConnectionStrings__DefaultConnection` and the team's normal `Jwt__Key`, `Jwt__Issuer`, and `Jwt__Audience` values in user secrets or environment variables. Keep these values out of Git. Use the existing Identity `Admin` role for the admin test account.

From the repository root, apply the migrations and start the backend:

```sh
dotnet ef database update --project srcs/requirements/backend
dotnet run --project srcs/requirements/backend
```

See the [backend test instructions](../../../../tests/data-export/README.md) for the disposable SQL Server and SMTP tests.

## Update an existing database

Back up the database and stop all backend instances before updating. Apply the migrations with the new backend. Start the new version after the update succeeds.

`RemoveFinancialImport` drops the former mapping and namespace-state tables. It removes tracking metadata and preserves financial rows, accounts, export requests, and email jobs. Earlier migration IDs stay in the project so databases that already applied them can upgrade normally. The old namespace enforcement step is skipped if it has not been applied yet, so a database with legacy mappings can reach the cleanup without a key or a backfill.

Verify the updated database on a disposable copy before deployment. The cleanup is permanent. To return to the previous version with its mapping history, use a pre-upgrade database backup and its matching backend version. The team Category schema is outside this update.

## Email

Set these values for the backend:

- `Email__SmtpHost`, `Email__SmtpPort`, and `Email__FromAddress` for the server and sender.
- `Email__FromName` for an optional display name.
- `Email__Username` and `Email__Password` if the server requires a login.

The backend sends through SMTP with TLS. The worker retries failed decisions from 5 seconds up to 1 hour between attempts. A restart just after the server accepts a message can result in a second copy of the email.

## Docker deployment

Supply the same settings through the deployment environment. Apply EF migrations as a separate deployment step before opening the API. Use the regular `/api/` proxy for downloads and `/api/privacy/events`. The team frontend uses `VITE_API_URL=/api` when built for that proxy. No financial upload route or dedicated upload size setting is needed.
