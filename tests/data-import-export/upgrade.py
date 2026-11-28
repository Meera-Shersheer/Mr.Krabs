"""Upgrade real legacy rows through the EF migration and HMAC backfill sequence."""
import base64
import hashlib
import secrets
import uuid

import run as qa


def migrate(target, env):
    qa.command(["dotnet","ef","database","update",target,"--no-build"],env)


def maintain(action, env):
    qa.command(["dotnet","bin/Debug/net10.0/backend.dll","--"+action+"-backup-namespaces"],env)


def main():
    env = qa.setup()
    migrate("AddImportedRecordMappings",env)
    with qa.api(env):
        token, workspace, uid, _ = qa.account()
        legacy = str(uuid.uuid4()) + ":73"  # No live source user is required.
        qa.sql(f"INSERT INTO Categories(WorkspaceId,CreatedByUserId,Name) VALUES({workspace},'{uid}',N'Legacy category')")
        local = int(qa.sql(f"SELECT Id FROM Categories WHERE WorkspaceId={workspace}"))
        digest = hashlib.sha256(b'{"Id":91,"Name":"Legacy category"}').hexdigest().upper()
        qa.sql(f"INSERT INTO ImportedRecordMappings(UserId,SourceNamespace,EntityType,SourceRecordId,DestinationRecordId,ContentHash) "
               f"VALUES('{uid}','{legacy}','Category',91,{local},'{digest}')")
        payload = qa.fixture(legacy,False)
        payload["categories"] = [dict(id=91,name="Legacy category")]
        qa.check("Incomplete migrations fail closed before writing mappings", qa.imp(token,payload)[0] == 503)
    where = f"WHERE UserId='{uid}'"
    original = qa.sql("SELECT Id,DestinationRecordId,SourceRecordId,ContentHash FROM ImportedRecordMappings "+where)
    migrate("AddBackupNamespaceState",env)
    maintain("audit",env)
    maintain("backfill",env)
    protected = qa.sql("SELECT SourceNamespace FROM ImportedRecordMappings "+where)
    qa.check("HMAC conversion protects namespace and preserves IDs and content hash", protected.startswith("hmac-v1:") and
        len(protected) == 72 and legacy not in protected and
        qa.sql("SELECT Id,DestinationRecordId,SourceRecordId,ContentHash FROM ImportedRecordMappings "+where) == original)
    maintain("backfill",env)
    qa.check("Backfill is repeatable", qa.sql("SELECT SourceNamespace FROM ImportedRecordMappings "+where) == protected)
    migrate(qa.FINAL_MIGRATION,env)
    for name, statement in (("raw namespace constraint",f"UPDATE ImportedRecordMappings SET SourceNamespace='{legacy}' {where}"),
        ("unique mapping index",f"INSERT INTO ImportedRecordMappings(UserId,SourceNamespace,EntityType,SourceRecordId,DestinationRecordId,ContentHash) "
         f"SELECT UserId,SourceNamespace,EntityType,SourceRecordId,DestinationRecordId,ContentHash FROM ImportedRecordMappings {where}")):
        blocked = False
        try:
            qa.sql(statement)
        except RuntimeError:
            blocked = True
        qa.check("SQL Server enforces "+name, blocked and qa.count("ImportedRecordMappings", f"UserId='{uid}'") == 1)
    with qa.api(env):
        replay = qa.imp(token,dict(payload,sourceNamespace=legacy.upper()+" "))
        qa.check("Legacy backup from absent source remains idempotent", replay[0] == 200 and replay[1]["skipped"] == 1)
    for name, replacement in (("wrong",base64.b64encode(secrets.token_bytes(32)).decode()),("missing",None)):
        options = env.copy()
        if replacement is None:
            options.pop(qa.KEY)
        else:
            options[qa.KEY] = replacement
        with qa.api(options):
            qa.check(name+" key blocks Merge and Replace without deleting records", qa.imp(token,payload)[0] == 503 and
                qa.imp(token,payload,"replace")[0] == 503 and qa.count("Categories",f"WorkspaceId={workspace}") == 1 and
                qa.sql("SELECT SourceNamespace FROM ImportedRecordMappings "+where) == protected)


if __name__ == "__main__":
    main()
