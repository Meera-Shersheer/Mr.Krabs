# Backend export tests

These tests start their own API on loopback. Each run creates a database with a new name in a local SQL Server container. The fixture inserts its own accounts and financial records. It uses the SQL Server container password without printing it. Use a disposable test container with the SQL Server `sqlcmd` tools installed. The tests leave the disposable databases available for inspection.

On the GDPR branch, run `python3 tests/data-export/gdpr.py` after authentication and real-time changes are integrated. Use a disposable account to test an approved deletion, then check whether its previous session can still access protected APIs or receive events on an open SignalR connection.

From the repository root, with the project's .NET SDK, matching `dotnet ef`, Docker and Python 3 available, run:

```bash
dotnet build srcs/requirements/backend/backend.csproj
python3 tests/data-export/run.py
python3 tests/data-export/export_bytes.py
python3 tests/data-export/direct_email.py
python3 tests/data-export/upgrade.py
```

The default container name is `nora-fintracker-sql2022`, with SQL Server published on loopback port `14333`. Set `EXPORT_SQL_CONTAINER` and `EXPORT_SQL_PORT` for a different local test container. `EXPORT_TEST_URL` sets the loopback API address. The email test also uses OpenSSL to create a temporary local TLS certificate. On branches with GDPR, add `--gdpr` to the email test to check the deletion confirmation.

- `run.py` checks approved downloads, JSON and CSV, workspace isolation, request races, and saved and live notifications.
- `export_bytes.py` checks the exact file and row limits.
- `direct_email.py` checks direct TLS confirmation emails and what happens when SMTP is unavailable.
- `upgrade.py` tests upgrades from earlier database versions and compares financial records and approval history before and after.
