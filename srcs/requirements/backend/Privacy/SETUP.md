# Data Import and Export Setup

## Database and key

Set `ConnectionStrings__DefaultConnection` for the target SQL Server database. Set the team's sign-in values in `Jwt__Key`, `Jwt__Issuer`, and `Jwt__Audience`.
Run the database commands from the repository root using the .NET SDK and EF Core tools. Compose starts the services. Run the migrations before opening the API to users.

Generate 32 random bytes once per database and encode them in Base64. Store this value in a secret store as `Privacy__SourceNamespaceKey`. Give the same key to the API and the maintenance commands. All API instances that share a database need the same key. Keep credentials and keys out of Git, command arguments, and logs.

Back up the key with the database. Import returns `503` if the namespace setup is incomplete or the key is wrong. The stored HMAC values depend on the original key. A key change needs a planned upgrade that can still read the old mappings.

## Run the migrations

Run these commands only on the database you intend to update.

### New database

Apply all the migrations, then register the namespace key.

```sh
backend=srcs/requirements/backend
dotnet ef database update AddExportDecisionEmails --project "$backend"
dotnet run --no-launch-profile --project "$backend" -- --backfill-backup-namespaces
```

### Database with old source IDs

Back up the database and its configuration first. Stop all API instances and other processes that write import mappings. Keep them stopped until the upgrade is verified.

```sh
backend=srcs/requirements/backend
dotnet ef database update AddBackupNamespaceState --project "$backend"
dotnet run --no-launch-profile --project "$backend" -- --audit-backup-namespaces
dotnet run --no-launch-profile --project "$backend" -- --backfill-backup-namespaces
dotnet ef database update AddExportDecisionEmails --project "$backend"
```

The audit checks that old source IDs can be converted without changing which backups they match. It reports counts. Stop if the audit or conversion reports a conflict. The conversion saves the protected IDs and the key check in one transaction. You can rerun the conversion with the original key. It checks the protected IDs already in the database. The final update adds the database rule for protected IDs and the export request and email tables.

If testing on a disposable copy, Merge a previously imported backup to check that records are skipped. Keep that test off the live data. The team has a separate known Category migration discrepancy. These migrations focus on the import mappings and export requests.

### Database with protected source IDs

Apply pending migrations forward.

```sh
dotnet ef database update AddExportDecisionEmails --project srcs/requirements/backend
```

Keep the original key. Targeting an older migration on an upgraded database can remove newer tables and request history.

## Recovery

A failed conversion rolls back the mapping changes and key check. If a completed conversion must be undone, keep the API stopped. Restore the pre-upgrade database backup with the matching API version and configuration. A schema rollback alone cannot bring back the old source IDs. If users have already written new data, agree on how to save those changes before restoring the backup.

Old backup files and pre-upgrade database copies can still contain readable IDs. Store them securely.

## Admin and email

Use the existing Identity `Admin` role. Assign it through the team's account setup process.

Set these values for the backend.

- `Email__SmtpHost` and `Email__SmtpPort` for the SMTP server.
- `Email__FromAddress` for the sender address.
- `Email__FromName` if a display name is needed.
- `Email__Username` and `Email__Password` if the server requires a login.

The SMTP sender uses TLS. Check the SMTP settings if emails stay queued. The worker retries with delays from 5 seconds up to 1 hour. The request history shows the saved decision while email is pending. If the backend stops just after SMTP accepts a message, the worker may send that email again.

## Nginx and frontend build

The deployment teammate should add this block inside the existing Nginx server block. It lets the import route accept 4 MiB. Keep the regular `/api/` route for the other endpoints.

```nginx
location = /api/privacy/import {
    client_max_body_size 4m;
    proxy_pass http://backend:8080;
}
```

For the team proxy, build the frontend with `VITE_API_URL=/api`. The Dockerfile build step is:

```dockerfile
RUN VITE_API_URL=/api npm run build
```

Rebuild the image after changing the build value. The value goes into the built frontend files. Use the same `/api` base for SignalR long polling.

See the [backend testing instructions](../../../../tests/data-import-export/README.md) for a disposable database and HTTPS proxy test.
