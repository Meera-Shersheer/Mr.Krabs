# Financial Data Export

## What I did

- I added JSON and CSV downloads for the user's personal workspace. The file has categories, transactions, budgets, saving goals, and contributions.
- I added a request history for users and an approval queue for admins. The decision stays in the database even if the admin or user is offline.
- I added live updates and confirmation emails.

## How it works

1. The user picks JSON or CSV. The frontend sends the format and the user's bearer token. The backend checks who owns the personal workspace. It saves a pending request and a confirmation in the user's notification inbox.
2. The backend sends `ComplianceQueueChanged` to connected admins. An offline admin can load the same queue when they sign in.
3. An admin approves or rejects a pending request. They can also revoke an approved request that is still valid and unused. The backend saves the decision.
4. The requester receives `ExportRequestsChanged`. The backend attempts to send a short email about the saved decision during the same request. The email has no report or financial data.
5. After approval, the frontend sends the request ID to download. The backend checks the requester, approved format, expiry, and workspace again. It reads all rows in a single database transaction so the record lists agree.
6. The backend makes the file from the data at download time. Once the file is ready, the first successful request uses the approval. It lasts up to 24 hours and can be used once. Admins can see request details in the queue and cannot download the report.

## Files

| File | What it does |
| --- | --- |
| `Controllers/ExportRequestsController.cs` | Receives financial requests, saves decisions, sends confirmation emails, and checks download permission. |
| `Services/ExportService.cs` | Reads the approved workspace, checks the file limits, and makes JSON or CSV. |
| `Privacy/PersonalExportWorkspace.cs` | Checks ownership and whether the workspace contains another user's data. |
| `Privacy/FinancialExportData.cs` and `FinancialExportCsv.cs` | Define the data in the file and write CSV. CSV names that look like formulas are escaped. |
| `Privacy/PrivacyResult.cs` | Shares the results used by privacy operations. |
| `Privacy/ExportRequest.cs` | Describes the saved export request. |
| `Services/IEmailSender.cs` and `Services/SmtpEmailSender.cs` | Use the team's SMTP settings and sender. |
| `Data/AppDbContext.cs` and `Migrations/` | Store export requests and bring older databases to the same final schema. See [Setup](SETUP.md) for the migration list. |
| `Program.cs` | Registers the export and email services and maps the existing SignalR hub for privacy events. |
| `tests/data-export/run.py`, `export_bytes.py`, `direct_email.py`, and `upgrade.py` | Check the API, download limits, email and database upgrades on disposable SQL Server databases. |
| `Privacy/README.md`, `Privacy/SETUP.md`, and `tests/data-export/README.md` | Explain the module, setup and local tests. |

## APIs

Send `Authorization: Bearer <token>` with each request. The paths below include the `/api` prefix.

| Method and path | Who uses it and what to send | Response and frontend action |
| --- | --- | --- |
| `POST /api/privacy/export-requests` | User sends `{"purpose":"financial","format":"json"}` or `csv`. | `201` with `id` and `status`. Show the request in the user's history. An equivalent pending request returns `409`. |
| `GET /api/privacy/export-requests?page=1` | User loads their own requests. | `200` with up to 50 requests. Refresh on `ExportRequestsChanged`. |
| `GET /api/admin/compliance/export-requests?page=1&status=pending` | Admin loads the queue. The `status` filter is optional. | `200` with request details. Refresh on `ComplianceQueueChanged`. |
| `POST /api/admin/compliance/export-requests/{id}/{decision}` | Admin sends `approve`, `reject`, or `revoke` in the path. No body is needed. | `200` with `id`, `status`, `expiresAt`, and `confirmationEmail` (`sent` or `unavailable`). Reload the queue if the server returns `409` because the request was already decided. |
| `GET /api/privacy/export?requestId={id}&format=json` | Requester sends the approved ID. The optional `format` must match the request. | The file on `200`. Use the filename in `Content-Disposition` and refresh the request status. |
| `GET /api/notifications` | The user loads their saved notifications through the team's existing API. | Refresh the notification inbox on `NotificationsUpdated`. The submission confirmation is available even if the user was offline. |
| `/api/privacy/events` | Users and admins connect to SignalR with a bearer token and long polling. | The requester receives `NotificationsUpdated` on submission and `ExportRequestsChanged` on decisions. Admins receive `ComplianceQueueChanged` to reload the queue. The events carry no report or request details. |

JSON lists are `transactions`, `categories`, `savingGoals`, `budgets`, and `contributions`. The `userInfo` object contains the account name and email. An empty workspace still returns all five lists. The JSON keeps record IDs for links, such as a transaction's category. CSV includes the five record types and their links in one table. Text cells keep quotes, commas, and line breaks. Names that look like spreadsheet formulas are escaped. Keep both file types private.

## Scenarios I handled

| Scenario | What the backend does |
| --- | --- |
| No, pending, rejected, expired, revoked, or used approval | Returns `403` to the requester. A second download using a consumed ID also returns `403`. |
| Different user or wrong format | A different user gets `404`. A format mismatch gets `400`. |
| Admin tries to download | Returns `403`. The admin queue shows request details only. |
| Personal workspace changes or includes other users' data | Blocks the export. A missing personal workspace returns `404`. Conflicting scope or links return `409`. The approval stays unused. |
| Two approvals or two downloads arrive together | Only one of each can succeed for the same request. |
| SMTP is down | The decision still applies. The backend logs the failure and returns `confirmationEmail: "unavailable"`. |
| Export exceeds 10,000 records or 4 MiB | Returns `409` and leaves the approval unused. The limit applies to the chosen file format. |

## Setup

The backend runs against SQL Server. I reused the team’s Identity roles, workspace membership and financial models, `Notification` records, `FinancialTrackerHub`, and SMTP sender. The database teammate runs the EF migrations. The deployment teammate sets up email and the API proxy. See [Setup](SETUP.md) for local commands, email settings, and deployment details.

## How to test

1. In Postman, sign in as a regular user and an admin. Keep their bearer tokens in separate variables.
2. With the user token, send the financial request from the API table. Copy the returned `id`. Try downloading with that ID and check that the backend returns `403`.
3. With the admin token, check that the request appears in the queue. Approve it using the admin decision endpoint.
4. Switch back to the user token and download the file. Repeat with the same ID and check that it returns `403`.
5. Ask for CSV in a new request and repeat. Try rejection and revocation in separate requests.

See the [backend test instructions](../../../../tests/data-export/README.md) for the SQL Server regression tests.

## Study order

1. Start with `ExportRequestsController.cs`. Follow a request from `Submit` to `Decide` to `Financial`.
2. Read `ExportRequest.cs` and the matching configuration in `AppDbContext.cs`. Notice how the unique pending request index handles two clicks at the same time.
3. Read `PersonalExportWorkspace.cs` and `ExportService.cs`. Check why ownership is verified at submission and again when downloading. The read transaction keeps linked records consistent while someone edits the workspace.
4. Follow the rows through `FinancialExportData.cs` and `FinancialExportCsv.cs`. Read the tests for an exact 4 MiB file and for a second download using the same approval.

**Evaluation questions.** Why can an admin approve a request but get `403` when downloading? When is the approval marked as used? What happens to the approval when file generation fails or SMTP is unavailable?

JSON and CSV cover the requester’s personal workspace. Analytics and personal data reports have their own routes and scopes. Approvals last 24 hours and allow one download under the current team rules.
