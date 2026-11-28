"""Exercise exact exported bytes through the approved download and real restore."""
import run as qa


def main():
    env = qa.setup()
    qa.command(["dotnet","ef","database","update",qa.FINAL_MIGRATION,"--no-build"],env)
    qa.command(["dotnet","bin/Debug/net10.0/backend.dll","--backfill-backup-namespaces"],env)
    with qa.api(env):
        sender, workspace, _, _ = qa.account()
        receiver, destination, _, _ = qa.account()
        admin, _ = qa.administrator()
        assert qa.imp(sender, qa.fixture())[0] == 200
        qa.sql(f"UPDATE Transactions SET Name=N'x' WHERE WorkspaceId={workspace}")
        _,_,_,original = qa.exported(sender,admin)
        size = qa.LIMIT - len(original) + 1
        qa.sql(f"UPDATE Transactions SET Name=REPLICATE(CONVERT(nvarchar(max),N'x'),{size}) WHERE WorkspaceId={workspace}")
        status, _, _, report = qa.exported(sender,admin)
        qa.check("An approved 4 MiB JSON export restores byte-for-byte with all records",
            status == 200 and len(report) == qa.LIMIT and qa.imp(receiver,report,"replace")[0] == 200 and
            qa.count("Transactions",f"WorkspaceId={destination} AND DATALENGTH(Name)={size*2}") == 1)
        qa.sql(f"UPDATE Transactions SET Name=REPLICATE(CONVERT(nvarchar(max),N'x'),{size+1}) WHERE WorkspaceId={workspace}")
        rid = qa.approved(sender,admin)
        qa.check("Export refuses one byte over the limit without consuming approval",
            qa.download(sender,rid)[0] == 409 and
            qa.count("ExportRequests",f"Id='{rid}' AND DownloadedAt IS NULL") == 1)


if __name__ == "__main__":
    main()
