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

## Database files

The final schema adds one module table, `ExportRequests`. It keeps the user, purpose, format, optional workspace and analytics filters, status, and timestamps. A unique filtered index limits each user to one pending request per purpose and format. Other indexes support the admin queue and user history. The user relationship removes the request rows when that Identity account is deleted.

- `20261128121805_AddExportRequests` adds the request table, user relationship, and indexes. `20261128122154_AddAnalyticsExportScope` adds the dates and optional category.
- The published `20261123122346_AddImportedRecordMappings`, `20261125110433_AddBackupNamespaceState`, `20261125110519_EnforceProtectedBackupNamespaces`, and `20261128124623_AddExportDecisionEmails` files and their designers keep older database histories usable.
- `20261125110500_PrepareLegacyImportCleanup` lets an older database with retired rows reach the cleanup. `20261128202648_RemoveFinancialImport` drops the two retired import tables. `20261128213525_RemoveExportDecisionEmailQueue` drops the retired email job table.
- The designer files are generated EF models for each step. `AppDbContextModelSnapshot.cs` describes the final model for the next EF migration.

The cleanup preserves financial records, approval history, accounts, and notifications. The old tracking and email job rows are removed. The existing team schema is outside this update.
