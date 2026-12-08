"""Exercise the output byte and record caps with approved downloads."""
import run as qa


def main():
    env = qa.setup()
    qa.migrate(env)
    with qa.api(env):
        user, workspace, uid, _ = qa.account()
        admin, _ = qa.administrator()
        qa.financial_fixture(workspace, uid)
        for fmt in ("json", "csv"):
            qa.sql(f"UPDATE Transactions SET Name=N'x' WHERE WorkspaceId={workspace}")
            status, _, _, small = qa.exported(user, admin, fmt)
            assert status == 200
            size = qa.LIMIT - len(small) + 1
            qa.sql(f"UPDATE Transactions SET Name=REPLICATE(CONVERT(nvarchar(max),N'x'),{size}) WHERE WorkspaceId={workspace}")
            status, _, _, report = qa.exported(user, admin, fmt)
            qa.check(f"Approved {fmt} export allows exactly 4 MiB", status == 200 and len(report) == qa.LIMIT)
            qa.sql(f"UPDATE Transactions SET Name=REPLICATE(CONVERT(nvarchar(max),N'x'),{size+1}) WHERE WorkspaceId={workspace}")
            rid = qa.approved(user, admin, fmt)
            qa.check(f"{fmt} one byte over the limit leaves approval unused", qa.download(user, rid, fmt)[0] == 409 and
                     qa.count("ExportRequests", f"Id='{rid}' AND DownloadedAt IS NULL") == 1)
        qa.sql(f"UPDATE Transactions SET Name=N'x' WHERE WorkspaceId={workspace}; "
               f"UPDATE AspNetUsers SET FullName=REPLICATE(CONVERT(nvarchar(max),N'x'),{qa.LIMIT + 1}) WHERE Id='{uid}'")
        rid = qa.approved(user, admin)
        qa.check("Oversized profile blocks JSON and leaves its approval unused", qa.download(user, rid)[0] == 409 and
                 qa.count("ExportRequests", f"Id='{rid}' AND DownloadedAt IS NULL") == 1)
        qa.check("CSV can download the same workspace without exporting the profile", qa.exported(user, admin, "csv")[0] == 200)
        qa.sql(f"UPDATE AspNetUsers SET FullName=N'Export Test' WHERE Id='{uid}'")
        qa.check("JSON still includes the profile when it fits", qa.download(user, rid)[1]["userInfo"]["FullName"] == "Export Test")
        qa.sql(f"UPDATE Transactions SET Name=N'x' WHERE WorkspaceId={workspace}; "
               f"INSERT INTO Transactions (Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId) "
               f"SELECT TOP(9995) N'Row',1,'2025-11-15',1,c.Id,{workspace},'{uid}' FROM Categories c "
               f"CROSS JOIN sys.all_objects a CROSS JOIN sys.all_objects b WHERE c.WorkspaceId={workspace}")
        response = qa.exported(user, admin)
        qa.check("Exactly 10,000 financial records can be exported", response[0] == 200 and
                 len(response[1]["transactions"]) == 9996)
        qa.sql(f"INSERT INTO Transactions (Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId) "
               f"SELECT TOP(1) Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId FROM Transactions WHERE WorkspaceId={workspace}")
        qa.check("10,001 records are rejected without truncation", qa.exported(user, admin)[0] == 409)


if __name__ == "__main__":
    main()
