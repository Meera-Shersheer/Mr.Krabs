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

Back up the database and stop all backend instances before updating. Use `dotnet ef database update --project srcs/requirements/backend` so EF Core can check the database's actual migration history. Test the update on a disposable copy before deployment. Start the new backend after the update succeeds. The upgrade removes old pending email jobs and keeps saved requests and decisions.

## Email

Set these values for the backend:

- `Email__SmtpHost`, `Email__SmtpPort`, and `Email__FromAddress` for the server and sender.
- `Email__FromName` for an optional display name.
- `Email__Username` and `Email__Password` if the server requires a login.

These are the same SMTP settings used for the authentication emails. The sender uses TLS. The API attempts delivery after saving the decision or deleting the account. SMTP failures are logged and the completed operation still applies.

## Docker deployment

Supply the same settings through the deployment environment. Apply EF migrations as a separate deployment step before opening the API. Use the regular `/api/` proxy for downloads and `/api/privacy/events`. The team frontend uses `VITE_API_URL=/api` when built for that proxy.
