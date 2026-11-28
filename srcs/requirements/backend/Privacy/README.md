# Data Import and Export

## What I did

- **JSON export.** I added a backup of the personal workspace. It includes categories, transactions, budgets, saving goals, and contributions. It keeps the links between records so the file can be restored later.
- **CSV export.** I added a spreadsheet version of the same financial records. I escaped names that a spreadsheet could read as formulas.
- **Export approval.** I added a request list for users and a queue for admins. Users can download their own file once, within 24 hours of approval.
- **JSON Merge and Replace.** I added two ways to restore a backup. Merge adds new records and checks which ones were already imported. Replace restores the whole personal workspace from the file.
- **Notifications and email.** I added live updates for the two request lists. I also added an email queue so a decision can be saved even if the email server is down.
- **Older backups.** I kept the JSON format. The mapping table now stores a protected version of the source ID. A database upgrade converts old mappings so the same files can still be recognized.

## How it works

### Export

1. The user chooses JSON or CSV. The frontend sends the choice and the user's bearer token.
2. The backend checks that the user owns one personal workspace and that it contains only their data. It saves a pending request in the database.
3. The backend tells connected admins to refresh their queue. An admin who signs in later can load the same queue from the database.
4. An admin approves or rejects a pending request. They can also revoke an approval that is still valid and unused. The backend checks the admin's current role before saving the decision.
5. The backend saves the decision and an email job together. It tells the requester and admins to refresh their lists. An email worker sends the confirmation separately and retries after a failure.
6. The requester downloads using the request ID. The backend checks the request owner, approval, format, and workspace again. It reads the records together and builds the file at download time.
7. Once the file is ready, the backend marks the approval as used and sends the file. Two requests can race for the same approval, but only one can get the file.

JSON files can include account information as well as financial records. Keep them private.

### Import

1. The user picks a JSON backup and chooses Merge or Replace. The frontend sends the original file as the request body. Ask for confirmation before sending a Replace request.
2. The backend checks the file size, record count, and JSON structure. It checks the amounts and dates, looks for duplicate IDs and names, and checks that each transaction, budget, and contribution points to a record in the file.
3. The backend finds the caller's personal workspace. It checks the source ID and the database key. It uses the backup's record IDs to read the links. The backend chooses the destination workspace and sets the owner.
4. **Merge** looks up the source record in the mapping table. For example, if transaction 12 in the backup already maps to local transaction 91 and the source record is the same, it skips it. New records get local IDs, and the backend saves a mapping for each one. It uses those IDs to connect transactions and budgets to categories, and contributions to goals.
5. **Replace** checks whether other workspaces depend on the user's categories. If replacement is safe, it removes the existing personal financial records and import mappings, then creates the records and links from the file.
6. Both modes save their changes in one database transaction. The backend returns the number of records imported or updated and the number skipped after the import is saved.

## Files

Paths below are relative to `srcs/requirements/backend`, unless stated otherwise.

| File | What it does and why I used it |
|---|---|
| `Controllers/PrivacyController.cs` | Receives the raw JSON for Import, applies the request size limit, and sends the user's request to `ImportService`. |
| `Controllers/ExportRequestsController.cs` | Handles request submission, lists, admin decisions, and downloads. Its `SubmitRequest` DTO reads the requested purpose and format. |
| `Services/ExportService.cs` | Reads the workspace and its records in one consistent snapshot. It checks that the JSON backup can be restored and returns the requested file. |
| `Privacy/BackupCsv.cs` | Turns the checked backup records into CSV and protects spreadsheet cells that look like formulas. |
| `Services/ImportService.cs` | Decides which records to keep, add, or replace. It links the records to their new local IDs and saves the changes with their mappings. |
| `Dtos/PrivacyImportDto.cs` | Describes the five record types in the JSON. `BackupContents` groups the checked records so Export and Import can reuse the same format checks. |
| `Privacy/BackupValidation.cs` and `Privacy/BackupLimits.cs` | Check the backup fields and links. The limits file keeps the API and file checks on the same size and record limits. |
| `Privacy/PersonalBackupWorkspace.cs` | Finds the personal workspace and checks for other users' data. Replace also uses it to check whether another workspace uses a category it would remove. |
| `Models/ImportedRecordMapping.cs` | The existing mapping model. It links a source record to a local record and stores a hash so Merge can spot changes in the source. |
| `Privacy/BackupSourceNamespace.cs` and `Privacy/BackupNamespaceState.cs` | The first file protects the source ID using HMAC. The second stores a check value so the backend can tell whether it has the right key. |
| `Privacy/BackupNamespaceBackfill.cs` | Checks and converts old mapping IDs during a database upgrade. This keeps old JSON backups useful without losing the mapping history. |
| `Privacy/ExportRequest.cs` and `Privacy/ExportDecisionEmail.cs` | Store the request and its approval status, and the email job with its retry details. These tables let the queue survive a restart. |
| `Services/ExportDecisionEmailWorker.cs` and `Privacy/PrivacyEmail.cs` | The worker picks up queued emails and retries failures. `PrivacyEmail` calls the sender and handles common send errors. |
| `Services/IEmailSender.cs` and `Services/SmtpEmailSender.cs` | Define how the worker sends an email and send it through the configured SMTP server. |
| `Privacy/PrivacyResult.cs` | Gives the services a common way to return success, invalid data, a conflict, or another error to the controller. |
| `Data/AppDbContext.cs` | Registers the tables, keys, and rules that protect stored mappings and request records. |
| `Program.cs` | Registers the services, email worker, and SignalR route. It also starts the mapping audit or conversion when called with the maintenance command. |
| `Migrations/` | `AddBackupNamespaceState` adds the key check, then `EnforceProtectedBackupNamespaces` protects the mapping format. `AddExportRequests`, `AddAnalyticsExportScope`, and `AddExportDecisionEmails` add the request table, shared scope fields, and email queue. The generated designer files and model snapshot go with the migrations. Module 1 uses the financial export flow. |
| `Controllers/DashboardController.cs` | Includes my existing dashboard compatibility file so the backend builds with the current financial models. The import and export logic lives in the files above. |
| `tests/data-import-export/` (repo root) | Contains the backend tests and instructions for running them against disposable SQL Server databases. |

## APIs

Send an `Authorization: Bearer <token>` header. For financial exports, let the backend find the personal workspace. It rejects workspace IDs and filters in the submit body.

| Request | Who uses it | Inputs | Response and what the frontend should do |
|---|---|---|---|
| `POST /api/privacy/export-requests` | User | JSON body with `purpose: "financial"` and `format: "json"` or `"csv"` | `201` with `id` and `status`. Show the request as pending. |
| `GET /api/privacy/export-requests` | User | Optional `page`, starting at 1 | `200` with up to 50 requests. Show the status, expiry, and download date from the list. |
| `GET /api/admin/compliance/export-requests` | Admin | Optional `page` and `status`, such as `pending` | `200` with up to 50 requests. Show the queue and the available decisions. |
| `POST /api/admin/compliance/export-requests/{id}/{decision}` | Admin | Request ID and `approve`, `reject`, or `revoke` in the URL | `200` with `id`, `status`, `expiresAt`, and `confirmationEmail: "queued"`. Refresh the queue. If the backend returns `409`, reload the row before showing another action. |
| `GET /api/privacy/export?requestId={id}` | Requester | Approved request ID. Optional `format` must match the request. | `200` with the JSON or CSV attachment. Save the response as a file and refresh the history. For `403`, refresh the status and expiry. |
| `POST /api/privacy/import?mode=merge` or `?mode=replace` | User | Raw JSON file and `Content-Type: application/json`. Merge also accepts `conflictMode=keep-local`. | `200` with `mode`, `imported`, and `skipped`. Show the counts or show the error from the backend. |

If Import returns `503`, check the namespace setup and backup key in the [setup guide](SETUP.md).

Connect to `/api/privacy/events` with the bearer token using SignalR long polling.

- `ComplianceQueueChanged` tells admins to reload the queue after a submission or decision.
- `ExportRequestsChanged` tells the requester to reload their history after a decision.

Load the lists when opening the page or reconnecting. The events tell the frontend to fetch the latest data.

## Scenarios I handled

| Scenario | What the backend does |
|---|---|
| Someone opens the admin queue after being offline. | Loads the saved requests from the database. |
| A user submits the same format again while a request is pending. | Returns `409` for the duplicate pending request. |
| Someone is signed out or a regular user tries to decide a request. | Returns `401` without valid authentication or `403` without the admin role. |
| Someone tries to use another user's approved request. | Returns `404`. An admin gets request details through the queue and gets `403` from the download endpoint. |
| The request is pending, rejected, revoked, expired, or already used. | Returns `403` for the download. Asking for a different format on an eligible request returns `400`. |
| The workspace changes or has an invalid link when the user tries to download. | Refuses to generate the file and leaves the approval unused. |
| Two admins try to decide the same pending request. | Saves one decision and returns `409` for the other. |
| Two downloads use the same approval at the same time. | Only one can mark the request as used and receive the file. |
| The user imports the same backup again or runs Merge twice at once. | Uses the mappings and the database rules to prevent duplicate rows. An overlapping request can receive `409` and be retried. |
| A record in the source changed after the first import. | Returns `409` by default. The user can choose `keep-local` to keep their edited record and add other new records. |
| A mapped local record was deleted. | Returns `409`. Merge leaves the deleted record out, even with `keep-local`. |
| The user tries to Merge their own current workspace backup. | Returns `409`, including when the source ID has a different letter case. Use Replace to restore that file. |
| Replace would remove a category used by another workspace. | Returns `409` and leaves both workspaces intact. |
| The database rejects a write after Replace has started. | Rolls back the deletions, new records, and mappings. |
| The file is malformed or has missing data, duplicate records, or broken links. | Returns `400`. It also rejects invalid dates and amounts that cannot be saved exactly to the cent. |
| Two different backup categories match one local category in SQL Server. | Returns `409` so the two backup categories stay separate. |
| A mapped saving goal gets a new contribution in the source. | Adds the verified increase once and keeps the local contributions. If the source goes from 20 to 25 with one new contribution, a local balance of 23 becomes 28. |
| A goal has a balance above its target or below its listed contributions. | Rejects the backup. An incremental Merge that would exceed the local target returns `409`. |
| The email server is down or the API restarts. | Keeps the saved decision and retries the email from the database. |
| The file goes over 4 MiB or 10,000 records. | Returns `413` for the upload size or `400` for too many records. If a workspace is too large to export, it returns `409` and sends no file. |

## Setup

- **Database teammate.** Run the migrations and set the backup key. Import uses it to recognize where records came from and protect old mappings.
- **Admin setup teammate.** Assign the existing `Admin` role to the accounts that should review export requests.
- **Deployment teammate.** Configure SMTP for confirmation emails and allow 4 MiB uploads on the import route in Nginx.
- **Frontend teammate.** Use `/api` as the API base when building for the team proxy. Follow the API table and refresh the lists when SignalR sends an event.

The commands and recovery steps are in the [setup guide](SETUP.md). The Postman steps below run directly against the backend.

## Testing

I used disposable SQL Server databases. The counts below come from the Module 1 sign-off runs. I have not added the suites together because Chrome and Compose repeat some backend checks.

| Feature tested | Scenario | Result |
|---|---|---|
| Backend with SQL Server and HTTPS | Approval, access checks, JSON and CSV, bad files, Merge, Replace, rollback, and requests at the limits | 64 checks passed. A first Merge with 10,000 records and 4 MiB took about 39 seconds through Nginx. |
| Database upgrade | Old mappings, repeated conversion, wrong or missing key, and database rules | 8 checks passed. |
| Email | SMTP failure, retry after restart, and sending approval and rejection emails | 6 checks passed. |
| Export size | Restore an approved JSON export at 4 MiB, then try a file one byte larger | 2 checks passed. The larger export left approval unused. |
| Browser integration | Submit, approve and download, view status changes, and try Merge and Replace | 12 checks passed using the test frontend from sign-off. |
| Team Compose setup | Launch the three services with a test database, import at both limits, and download approved JSON | Passed with the settings in the setup guide. |

The [automated testing README](../../../../tests/data-import-export/README.md) has the commands.

### Try it in Postman

Use a disposable SQL Server database, an admin account, and two regular user accounts. Follow the new database steps in the [setup guide](SETUP.md) to set the connection and backup key. Use the project's local sign-in settings.

Run the backend directly from the repository root.

```sh
dotnet run --no-launch-profile --project srcs/requirements/backend -- --urls http://127.0.0.1:5189
```

In Postman, use `http://127.0.0.1:5189` as the base URL. Use the bearer token from sign-in for the account named in each step.

1. As the first user, send `POST /api/privacy/export-requests` with the JSON body below. Save the ID from the `201` response.

   ```json
   {
     "purpose": "financial",
     "format": "json"
   }
   ```

2. Try the download with that ID. Expect `403` while the request is pending.
3. Switch to the admin token. Open the pending queue and send `POST /api/admin/compliance/export-requests/{id}/approve`.
4. Switch back to the first user's token. Download the JSON file. Send the same download request again and expect `403`.
5. Use the second user's token. Send the file as the raw request body to `POST /api/privacy/import?mode=merge` with `Content-Type: application/json`. Run Merge again and check that the same records are skipped. Use a backup with records so you can compare the counts.
6. Try `?mode=replace` on the second disposable workspace. Check that its records now match the backup.
