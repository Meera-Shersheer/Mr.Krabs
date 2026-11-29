# Personal data and account deletion

I added an approved JSON report of the user's own data and an approved account deletion flow. The user confirms deletion with their current password after an admin approves it. Decisions and successful deletions use the team SMTP sender.

## Personal data report

1. With a user bearer token, send `POST /api/privacy/export-requests` with `{"purpose":"personal","format":"json"}`. Save the `id` from the `201` response.
2. With an admin bearer token, send `POST /api/admin/compliance/export-requests/{id}/approve`. The decision is saved first. The response shows whether the confirmation email was sent.
3. With the requester token, send `GET /api/privacy/personal-data?requestId={id}`. An approved request can be used once within 24 hours. The `200` response downloads `my-personal-data.json`.

| Section | What I include |
| --- | --- |
| `account` | The caller's account ID, username, full name, email, email confirmation flag, and phone number. |
| `memberships` | The caller's workspace IDs and names, roles, and join dates. |
| `invitations` | Sent and received invitation IDs, workspaces, states, dates, and direction. |
| `notifications` | Received messages and read states. Outgoing notifications show metadata only. |
| `exportRequests` | The caller's saved report requests and decision timestamps. |
| `financialRecords` | Categories, transactions, budgets, goals, and contributions authored by the caller in workspaces they can currently access. A record linked to a category in a different workspace has `CategoryId: null`. |

The report selects fields explicitly. Passwords, password hashes, security stamps, tokens, other users' profiles, and invitation contact details stay out of the report. Received notice text is included as it appeared in the caller's inbox. An account can see the download state as it was when the report was generated, before this approval is marked as used.

## Delete an account

1. With the user's bearer token, send `POST /api/privacy/account/deletion-requests` with an empty body. Save the `id` from the `201` response. The backend saves the request and a notice in the user's inbox. The user's inbox and the admin queue refresh through `NotificationsUpdated` and `ComplianceQueueChanged`.
2. With an admin token, use `GET /api/admin/compliance/export-requests?status=pending`. Deletion rows have `purpose: "deletion"` and `format: "none"`. Use `POST /api/admin/compliance/export-requests/{id}/approve` or `/reject`. An admin can also `/revoke` an unused, active approval. Admins cannot decide their own requests. A decision sends `ExportRequestsChanged` to the requester and attempts a direct email after the decision is saved.
3. With the same user's token, send `DELETE /api/privacy/account?requestId={id}` with `{"confirm":true,"password":"<current password>"}`. The approval lasts 24 hours. Identity verifies the password at this step. Admin approval by itself leaves the account and all its data intact.
4. The service claims the user's own approval and checks ownership and shared dependencies in the same transaction. It deletes owned personal workspace data, memberships, invitations, inbox notices and the account. The account relationship also removes the request rows. If the transaction rolls back, the approval remains available until expiry or revocation. The team SMTP sender attempts the final confirmation after commit.

The requester can use `GET /api/privacy/export-requests` to see the request status. The shared queue contains request metadata. Deletion approval cannot download a financial or personal report, and report approvals cannot delete an account. An email failure leaves the operation saved and reports the email as unavailable.

| Result | What it means |
| --- | --- |
| `200` | The account was deleted. `X-Privacy-Confirmation-Email` is `sent` or `unavailable`. |
| `400` or `401` | Confirm the request and provide a valid token and current password. A deleted account also gets `401` on the personal report routes. |
| `403` | Supply an active, approved deletion request for your own account. Pending, rejected, revoked, expired and other accounts' approvals do not authorize deletion. |
| `409` | The account owns an organization, is needed by shared data or a notice, or ran into a competing operation. Read the response for the reason. |

An organization member with no remaining dependencies can delete their account. The organization and its records belong to the workspace and are kept. Ownership transfer can leave notices in other inboxes. Actor-linked notices and required financial authorship need a team retention decision. The password confirmation uses the integrated Identity sign-in path. OAuth-only confirmation and end-to-end session revocation depend on the auth team's integration. Very large personal reports still use an in-memory JSON response.

## Files and study order

1. `Controllers/ExportRequestsController.Personal.cs` connects the personal download to the shared approval check and submits deletion requests. `ExportRequestsController.cs` saves requests, lists them, and records admin decisions.
2. `Privacy/PersonalDataExportService.cs` selects the report fields inside a consistent read transaction. Compare `workspaceIds` with the `CreatedByUserId` filters.
3. `Controllers/PrivacyController.cs` checks the password, calls the service, and sends the confirmation after a successful deletion.
4. `Services/AccountDeletionService.cs` checks and claims the approval, checks dependencies, and removes child rows before deleting the account. A failed database operation rolls back the deletion and the approval claim.
5. `Program.cs` registers the two GDPR services. This module uses the existing Identity, workspace, finance, invitation and notification tables, plus Module 1's approval table.
6. `tests/data-export/gdpr.py` exercises report scope and organization membership. `tests/data-export/direct_email.py --gdpr` checks the deletion confirmation.

**Evaluation questions.** Why are Identity credentials absent from the JSON? Why do we delete contributions before saving goals? What does the server do when someone else needs the account ID for a shared record? Why is the email sent after commit?
