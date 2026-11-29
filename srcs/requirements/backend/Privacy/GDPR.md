# Personal data and account deletion

I added a readable JSON report for a user's own data. It covers their account, workspace memberships, invitations, notifications, and financial records in workspaces they can access. It uses the export approval flow. The backend attempts to email the decision after saving it. The admin sees request details in the queue. The requester downloads the report.

1. Send `POST /api/privacy/export-requests` with `{"purpose":"personal","format":"json"}`.
2. An admin approves it through the existing queue.
3. The requester calls `GET /api/privacy/personal-data?requestId={id}` to download `my-personal-data.json`.

To delete a test account, send `DELETE /api/privacy/account` with a bearer token and `{"confirm":true,"password":"<current password>"}`. The API deletes the supported personal data in one transaction. It uses the shared SMTP sender to send a confirmation email after the transaction commits. The response header `X-Privacy-Confirmation-Email` is `sent` or `unavailable`. If SMTP is unavailable, the account remains deleted.

Transfer organization ownership first. If shared records or another user's notifications still need the account, the API returns `409` and keeps the data. Those cases need a team decision about how to keep shared history. This flow uses the current password sign-in implementation. OAuth-only confirmation and central session revocation depend on the team's authentication work.

Try the approval flow with a separate admin and requester. Then try deletion with a wrong password and verify the account still exists. Use the correct password on a disposable account and check that its login and report access stop working.
