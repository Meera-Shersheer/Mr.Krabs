"""Check failed downloads preserve the approval on disposable SQL Server."""

from concurrent.futures import ThreadPoolExecutor
import json
from time import monotonic, sleep

import run as qa


def main():
    env = qa.setup()
    qa.migrate(env)
    with qa.api(env):
        token, workspace, user, _ = qa.account()
        admin, _ = qa.administrator()

        legacy = qa.approved(token, admin)
        qa.sql(f"UPDATE ExportRequests SET WorkspaceId=NULL WHERE Id='{legacy}'")
        denied = qa.download(token, legacy)
        legacy_unused = qa.count("ExportRequests", f"Id='{legacy}' AND DownloadedAt IS NULL") == 1
        replacement = qa.download(token, qa.approved(token, admin))[0]
        print("Export failure evidence:", json.dumps({"scenario": "legacy", "status": denied[0],
              "approvalUnused": legacy_unused, "replacementStatus": replacement}), flush=True)
        qa.check("Legacy approval without a workspace returns 409 and remains unused",
                 denied[0] == 409 and legacy_unused and replacement == 200)

        qa.financial_fixture(workspace, user)
        approval = qa.approved(token, admin)
        # Hold a lock on the fixture table long enough to exercise the actual SQL command timeout.
        with ThreadPoolExecutor(max_workers=1) as pool:
            lock = pool.submit(qa.sql, """
                BEGIN TRANSACTION;
                SELECT COUNT(*) FROM Transactions WITH (TABLOCKX, HOLDLOCK);
                WAITFOR DELAY '00:00:36';
                ROLLBACK;
            """)
            for _ in range(30):
                if qa.count("sys.dm_tran_locks",
                    "resource_database_id=DB_ID() AND resource_type='OBJECT' "
                    "AND resource_associated_entity_id=OBJECT_ID('dbo.Transactions') "
                    "AND request_mode='X' AND request_status='GRANT'"):
                    break
                sleep(.1)
            else:
                raise AssertionError("The disposable SQL test lock was not acquired")
            started = monotonic()
            denied = qa.download(token, approval)
            elapsed = round(monotonic() - started, 2)
            lock.result()

        unused = qa.count("ExportRequests", f"Id='{approval}' AND DownloadedAt IS NULL") == 1
        retry = qa.download(token, approval)[0]
        print("Export failure evidence:", json.dumps({"scenario": "sql-timeout", "status": denied[0],
              "elapsedSeconds": elapsed, "approvalUnused": unused, "retryStatus": retry}), flush=True)
        qa.check("A timed-out financial snapshot can be retried with the same approval",
                 denied[0] == 409 and b"Please retry" in denied[3] and elapsed >= 25 and unused and retry == 200)


if __name__ == "__main__":
    main()
