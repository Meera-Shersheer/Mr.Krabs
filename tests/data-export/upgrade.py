"""Verify data preservation when upgrading from earlier published schemas."""
import uuid

import run as qa


BRIDGE = "20261125110500_PrepareLegacyImportCleanup"
PRESERVED_TABLES = ("AspNetUsers", "Workspaces", "WorkspaceMembers", "Notifications", "Categories", "Transactions",
                    "Budgets", "SavingGoals", "SavingGoalContributions", "ExportRequests")


def fingerprints(tables=PRESERVED_TABLES):
    return {table: qa.sql(f"SELECT CONVERT(varchar(64), HASHBYTES('SHA2_256', "
                         f"(SELECT * FROM dbo.{table} ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES)), 2)")
            for table in tables}


def upgrade(protected):
    qa.DATABASE = "ExportOnlyUpgradeQa_" + uuid.uuid4().hex[:12]
    env = qa.setup()
    qa.migrate(env, "AddExportDecisionEmails" if protected else "AddImportedRecordMappings")
    with qa.api(env):
        user, workspace, uid, _ = qa.account()
        _, other_workspace, other_uid, _ = qa.account()
        qa.financial_fixture(workspace, uid)
        qa.financial_fixture(other_workspace, other_uid)
        qa.sql(f"INSERT INTO Notifications(RecipientUserId,ActorUserId,Msg,CreatedAt,IsRead) "
               f"VALUES('{uid}','{uid}',N'Existing notification',SYSUTCDATETIME(),0)")

    if protected:
        namespace = "hmac-v1:" + "A" * 64
        # Reproduce the published history, with the original constraint and no new migration recorded yet.
        assert qa.count("sys.check_constraints", "name='CK_ImportedRecordMappings_SourceNamespaceHmacV1'") == 1
        qa.sql(f"DELETE FROM __EFMigrationsHistory WHERE MigrationId='{BRIDGE}'; "
               "INSERT INTO BackupNamespaceStates VALUES (1, REPLICATE('A', 64));")
        rid = str(uuid.uuid4())
        qa.sql(f"INSERT INTO ExportRequests(Id,UserId,Purpose,Format,Status,SubmittedAt,DecidedAt,ExpiresAt,WorkspaceId) "
               f"VALUES('{rid}','{uid}','financial','json','approved',SYSUTCDATETIME(),SYSUTCDATETIME(), "
               f"DATEADD(hour,24,SYSUTCDATETIME()),{workspace}); "
               f"INSERT INTO ExportDecisionEmails(RequestId,Decision,Attempts,NextAttemptAt) "
               f"VALUES('{rid}','approved',0,DATEADD(day,1,SYSUTCDATETIME()));")
        assert qa.count("ExportDecisionEmails", f"RequestId='{rid}'") == 1
        before = fingerprints()
    else:
        namespace = f"{uid}:{workspace}"
        before = fingerprints(PRESERVED_TABLES[:-1])

    qa.sql(f"INSERT INTO ImportedRecordMappings(UserId,SourceNamespace,EntityType,SourceRecordId,DestinationRecordId,ContentHash) "
           f"SELECT '{uid}', '{namespace}', 'transaction', 1, Id, REPLICATE('A', 64) "
           f"FROM Transactions WHERE WorkspaceId={workspace}")
    assert qa.count("ImportedRecordMappings", "1=1") == 1
    qa.migrate(env)
    if protected:
        # An early local cleanup may already have removed the retired tables.
        qa.sql(f"DELETE FROM __EFMigrationsHistory WHERE MigrationId='{BRIDGE}'")
    qa.migrate(env)
    label = "protected" if protected else "legacy"
    qa.check(f"Upgrade from {label} mappings removes obsolete tables and is repeatable", qa.import_tables() == 0 and
             qa.count("__EFMigrationsHistory", f"MigrationId='{BRIDGE}'") == 1)
    qa.check(f"Upgrade from {label} schema removes the retired email table",
             qa.count("sys.tables", "name='ExportDecisionEmails'") == 0)
    after = fingerprints() if protected else fingerprints(PRESERVED_TABLES[:-1])
    approval_history = " and approval history" if protected else ""
    qa.check(f"Upgrade from {label} mappings preserves users, workspaces, notices and financial rows{approval_history}", before == after)
    with qa.api(env):
        admin, _ = qa.administrator()
        if protected:
            reply = qa.download(user, rid)
        else:
            reply = qa.exported(user, admin)
        qa.check(f"Financial export works after {label} upgrade", reply[0] == 200 and len(reply[1]["transactions"]) == 1)


if __name__ == "__main__":
    upgrade(protected=False)
    upgrade(protected=True)
