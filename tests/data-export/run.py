"""Financial export and approval tests on a fresh SQL Server database."""
import csv
import io
import json
import os
from pathlib import Path
import secrets
import subprocess
import threading
import time
import urllib.error
import urllib.request
from urllib.parse import urlencode, urlparse
import uuid
from concurrent.futures import ThreadPoolExecutor
from contextlib import contextmanager
import tempfile

ROOT = Path(__file__).resolve().parents[2]
BACKEND = ROOT / "srcs/requirements/backend"
BASE = os.getenv("EXPORT_TEST_URL", "http://127.0.0.1:51925")
CONTAINER = os.getenv("EXPORT_SQL_CONTAINER", "nora-fintracker-sql2022")
DATABASE = "ExportOnlyQa_" + uuid.uuid4().hex[:12]
LIMIT = 4 * 1024 * 1024
FINAL_MIGRATION = "RemoveExportDecisionEmailQueue"
REQUESTS = "/api/privacy/export-requests"
QUEUE = "/api/admin/compliance/export-requests"
DELETION_REQUESTS = "/api/privacy/account/deletion-requests"


def check(name, condition):
    print("PASS" if condition else "FAIL", name, flush=True)
    assert condition, name


def sql(statement):
    result = subprocess.run(["docker", "exec", CONTAINER, "sh", "-c",
        'export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"; exec /opt/mssql-tools18/bin/sqlcmd '
        '-S localhost -U sa -C -b -h -1 -W -d "$1" -Q "$2"',
        "sql", DATABASE, "SET NOCOUNT ON; SET QUOTED_IDENTIFIER ON; " + statement],
        capture_output=True, text=True)
    if result.returncode:
        raise RuntimeError("Disposable fixture SQL failed")
    return result.stdout.strip()


def count(table, where):
    return int(sql(f"SELECT COUNT(*) FROM {table} WHERE {where}"))


def request(path, token=None, data=None, method=None, timeout=120):
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = "Bearer " + token
    if isinstance(data, dict):
        data = json.dumps(data, ensure_ascii=False).encode()
    origin = BASE
    assert urlparse(origin).hostname in {"127.0.0.1", "localhost", "::1"}, "Use a disposable loopback server"
    req = urllib.request.Request(origin + path, data=data, method=method, headers=headers)
    try:
        res = urllib.request.urlopen(req, timeout=timeout)
    except urllib.error.HTTPError as exc:
        res = exc
    with res:
        raw = res.read()
        try:
            body = json.loads(raw)
        except (ValueError, UnicodeError):
            body = raw
        return res.status, body, res.headers, raw


def account():
    creds = dict(email=f"module1-{uuid.uuid4().hex}@example.invalid", password="Qa9!" + secrets.token_urlsafe(24))
    assert request("/api/auth/register", data=creds)[0] == 200
    status, session, _, _ = request("/api/auth/login", data=creds)
    assert status == 200
    token = session["token"]
    return token, request("/api/workspaces/personal", token)[1]["id"], session["id"], creds


def administrator():
    token, _, uid, _ = account()
    sql("INSERT INTO AspNetRoles(Id,Name,NormalizedName) VALUES('module1-admin','Admin','ADMIN');"
        f"INSERT INTO AspNetUserRoles(UserId,RoleId) VALUES('{uid}','module1-admin');")
    return token, uid


def financial_fixture(workspace, user_id):
    sql(f"""
        INSERT INTO Categories (Name, WorkspaceId, CreatedByUserId)
            VALUES (N'Groceries عربي, "a"', {workspace}, '{user_id}');
        DECLARE @category int = SCOPE_IDENTITY();
        INSERT INTO Transactions (Name, Amount, Date, Type, CategoryId, WorkspaceId, CreatedByUserId)
            VALUES (N' ＝SUM(1,2)', 12.34, '2025-11-15', 1, @category, {workspace}, '{user_id}');
        INSERT INTO Budgets (CategoryId, MonthlyLimit, Date, WorkspaceId, CreatedByUserId)
            VALUES (@category, 50, '2025-11-01', {workspace}, '{user_id}');
        INSERT INTO SavingGoals (Name, SavedAmount, TargetAmount, WorkspaceId, CreatedByUserId)
            VALUES (N'Emergency', 20, 100, {workspace}, '{user_id}');
        DECLARE @goal int = SCOPE_IDENTITY();
        INSERT INTO SavingGoalContributions (SavingGoalId, CreatedByUserId, Amount, Date)
            VALUES (@goal, '{user_id}', 20, '2025-11-15');
    """)


def submit(token, fmt="json", purpose="financial", **scope):
    return request(REQUESTS, token, dict(format=fmt, purpose=purpose, **scope))


def decide(admin, rid, action="approve"):
    return request(f"{QUEUE}/{rid}/{action}", admin, method="POST")


def approved_deletion(token, admin):
    status, row, _, _ = request(DELETION_REQUESTS, token, method="POST")
    assert status == 201, status
    assert decide(admin, row["id"])[0] == 200
    return row["id"]


def delete_account(token, password, request_id=None, confirm=True):
    path = "/api/privacy/account" + (f"?requestId={request_id}" if request_id else "")
    return request(path, token, {"confirm": confirm, "password": password}, method="DELETE")


def download(token, rid="", fmt="", route="/api/privacy/export"):
    params = [part for part in (f"requestId={rid}" if rid else "", "format="+fmt if fmt else "") if part]
    return request(route + ("?" + "&".join(params) if params else ""), token)


def approved(token, admin, fmt="json"):
    result = submit(token, fmt)
    assert result[0] == 201, result[0]
    rid = result[1]["id"]
    assert decide(admin, rid)[0] == 200
    return rid


def exported(token, admin, fmt="json"):
    return download(token, approved(token, admin, fmt), fmt)


def race(left, right):
    barrier = threading.Barrier(2)
    def run(action):
        barrier.wait()
        return action()
    with ThreadPoolExecutor(max_workers=2) as pool:
        a = pool.submit(run, left)
        b = pool.submit(run, right)
        return a.result(), b.result()


def setup():
    db_password = subprocess.check_output(["docker", "exec", CONTAINER, "sh", "-c",
        'printf %s "$MSSQL_SA_PASSWORD"'], text=True)
    env = dict(os.environ, ASPNETCORE_URLS=BASE, ASPNETCORE_ENVIRONMENT="Production")
    env["ConnectionStrings__DefaultConnection"] = (
        f'Server=127.0.0.1,{os.getenv("EXPORT_SQL_PORT", "14333")};Database={DATABASE};'
        'User ID=sa;Password="' + db_password.replace('"', '""') + '";TrustServerCertificate=True')
    env.update(Jwt__Issuer="module1-fixture", Jwt__Audience="module1-fixture",
               Jwt__Key=secrets.token_urlsafe(48), Email__SmtpHost="127.0.0.1",
               Email__SmtpPort="1", Email__FromAddress="privacy@example.invalid",
               Email__Username="", Email__Password="")
    env["Logging__LogLevel__Default"] = "Warning"
    return env


def command(args, env):
    proc = subprocess.run(args, env=env, cwd=BACKEND, capture_output=True, timeout=120)
    assert proc.returncode == 0, f"Database setup command failed: {args[:4]}"


@contextmanager
def api(env):
    with tempfile.TemporaryFile() as log:
        proc = subprocess.Popen(["dotnet", str(BACKEND / "bin/Debug/net10.0/backend.dll")],
                                cwd=BACKEND, env=env, stdout=log, stderr=log)
        try:
            for _ in range(100):
                try:
                    if request("/api/privacy/export")[0] == 401:
                        break
                except OSError:
                    pass
                assert proc.poll() is None, "API process exited during startup"
                time.sleep(.2)
            else:
                raise AssertionError("API readiness timed out")
            yield proc, log
        finally:
            proc.terminate()
            proc.wait(timeout=15)



def migrate(env, target=FINAL_MIGRATION):
    command(["dotnet", "ef", "database", "update", target, "--no-build"], env)


def import_tables():
    return count("sys.tables", "name IN ('ImportedRecordMappings','BackupNamespaceStates')")


def listen_for_privacy_events(token):
    hub = "/api/privacy/events"
    status, negotiation, _, _ = request(hub + "/negotiate?negotiateVersion=1", token, method="POST")
    assert status == 200
    connection = hub + "?" + urlencode({"id": negotiation["connectionToken"]})
    assert request(connection, token, timeout=8)[0] == 200
    assert request(connection, token, b'{"protocol":"json","version":1}\x1e', method="POST", timeout=8)[0] == 200
    assert request(connection, token, timeout=8)[3].startswith(b"{}")
    return connection


def event_at(connection, token, name):
    status, _, _, raw = request(connection, token, timeout=8)
    return status == 200 and any(frame.get("target") == name and frame.get("arguments") == []
                                 for frame in (json.loads(part) for part in raw.split(b"\x1e") if part))


def main():
    env = setup()
    migrate(env)
    check("Fresh EF setup has no import tables", import_tables() == 0)
    with api(env):
        user, workspace, uid, _ = account()
        other, other_workspace, other_uid, _ = account()
        admin, _ = administrator()
        check("Retired import endpoint is unavailable", request("/api/privacy/import", user, {})[0] == 404)
        check("Anonymous download is blocked", download(None)[0] == 401)
        hub = "/api/privacy/events/negotiate?negotiateVersion=1"
        check("Approval hub requires authorization and supports long polling",
              request(hub, method="POST")[0] == 401 and any(
                  row["transport"] == "LongPolling" for row in request(hub, user, method="POST")[1]["availableTransports"]))
        check("Empty workspace returns all five empty lists", all(
            exported(user, admin)[1][key] == [] for key in ("transactions", "categories", "savingGoals", "budgets", "contributions")))

        financial_fixture(workspace, uid)
        financial_fixture(other_workspace, other_uid)
        sql(f"UPDATE Transactions SET Name=N'Other customer record' WHERE WorkspaceId={other_workspace}")
        sql(f"UPDATE SavingGoals SET SavedAmount=120 WHERE WorkspaceId={workspace}")
        check("Direct download requires an approved request", download(user)[0] == 403)
        notifications = "/api/notifications"
        notice_count = len(request(notifications, user)[1])
        other_notice_count = len(request(notifications, other)[1])
        admin_notice_count = len(request(notifications, admin)[1])
        replies = race(lambda: submit(user), lambda: submit(user))
        check("Concurrent submission creates only one pending request", sorted(reply[0] for reply in replies) == [201, 409])
        pending = request(REQUESTS, user)[1][0]["id"]
        check("Pending request persists in the offline admin queue", any(
            row["id"] == pending for row in request(QUEUE, admin)[1]) and
            count("ExportRequests", f"Id='{pending}' AND WorkspaceId={workspace}") == 1)
        check("Pending, duplicate and unauthorized decisions are blocked",
              download(user, pending)[0] == 403 and submit(user)[0] == 409 and
              decide(user, pending)[0] == 403 and request(QUEUE, user)[0] == 403)
        notices = request(notifications, user)[1]
        check("The offline requester can load one saved submission notice",
              len(notices) == notice_count + 1 and any(row["msg"] == "You submitted a data export request." and
                  row["actorUserId"] == uid and row["recipientUserId"] == uid and not row["isRead"] for row in notices))
        check("Submission notice is isolated to the requester",
              len(request(notifications, other)[1]) == other_notice_count and
              len(request(notifications, admin)[1]) == admin_notice_count and
              request(notifications + f"/{notices[0]['id']}", other)[0] == 403 and
              count("Notifications", f"RecipientUserId='{uid}' AND ActorUserId<>'{uid}'") == 0)
        decisions = race(lambda: decide(admin, pending), lambda: decide(admin, pending))
        check("Only one concurrent admin approval succeeds", sorted(reply[0] for reply in decisions) == [200, 409])
        check("A decision adds no cross-account deletion dependency",
              len(request(notifications, user)[1]) == notice_count + 1 and
              len(request(notifications, admin)[1]) == admin_notice_count)
        check("Approval is bound to the requester and format", download(other, pending)[0] == 404 and
              download(admin, pending)[0] == 403 and download(user, pending, "csv")[0] == 400)
        replies = race(lambda: download(user, pending), lambda: download(user, pending))
        check("Only one concurrent download succeeds", sorted(reply[0] for reply in replies) == [200, 403] and
              download(user, pending)[0] == 403)
        status, report, headers, raw = next(reply for reply in replies if reply[0] == 200)
        check("JSON has all financial records, links and stored savings without restore rules",
              all(len(report[key]) == 1 for key in ("transactions", "categories", "savingGoals", "budgets", "contributions")) and
              report["transactions"][0]["CategoryId"] == report["categories"][0]["Id"] and
              report["contributions"][0]["SavingGoalId"] == report["savingGoals"][0]["Id"] and
              report["savingGoals"][0]["SavedAmount"] == 120 and
              report["transactions"][0]["Amount"] == 12.34 and headers["Cache-Control"] == "no-store")
        check("Financial JSON omits namespace, internal account and workspace IDs, and other-user data",
              b"sourceNamespace" not in raw and b"WorkspaceId" not in raw and uid.encode() not in raw and
              b"PasswordHash" not in raw and b"Other customer record" not in raw)
        status, _, headers, raw = exported(user, admin, "csv")
        rows = {row["record_type"]: row for row in csv.DictReader(io.StringIO(raw.decode()))}
        check("CSV escapes formula text and keeps all five lists and multilingual names", status == 200 and
              headers["Content-Type"].startswith("text/csv") and len(rows) == 5 and
              rows["transaction"]["name"].startswith("' ＝") and rows["category"]["name"] == 'Groceries عربي, "a"')
        sql(f"UPDATE Transactions SET Name=N'متجر, \"a\"'+NCHAR(13)+NCHAR(10)+N'ligne 2' WHERE WorkspaceId={workspace}")
        status, _, _, raw = exported(user, admin, "csv")
        csv_rows = list(csv.DictReader(io.StringIO(raw.decode(), newline="")))
        check("Financial CSV preserves commas, quotes and line breaks in multilingual names",
              status == 200 and len(csv_rows) == 5 and
              next(row["name"] for row in csv_rows if row["record_type"] == "transaction") == 'متجر, "a"\r\nligne 2')

        rejected = submit(user)[1]["id"]
        assert decide(admin, rejected, "reject")[0] == 200
        revoked = approved(user, admin)
        assert decide(admin, revoked, "revoke")[0] == 200
        expired = approved(user, admin)
        sql(f"UPDATE ExportRequests SET ExpiresAt=DATEADD(minute,-1,SYSUTCDATETIME()) WHERE Id='{expired}'")
        check("Rejected, revoked and expired approvals cannot download", all(
            download(user, rid)[0] == 403 for rid in (rejected, revoked, expired)))

        rid = approved(user, admin)
        sql(f"UPDATE Workspaces SET Type=1 WHERE Id={workspace}")
        check("Lost workspace access blocks export without consuming approval", download(user, rid)[0] == 404 and
              count("ExportRequests", f"Id='{rid}' AND DownloadedAt IS NULL") == 1)
        sql(f"UPDATE Workspaces SET Type=0 WHERE Id={workspace}")
        sql(f"UPDATE Transactions SET CategoryId=(SELECT Id FROM Categories WHERE WorkspaceId={other_workspace}) "
            f"WHERE WorkspaceId={workspace}")
        check("Cross-workspace category links cannot leak through a report", download(user, rid)[0] == 409 and
              count("ExportRequests", f"Id='{rid}' AND DownloadedAt IS NULL") == 1 and
              count("Transactions", f"WorkspaceId={other_workspace}") == 1)
        sql(f"UPDATE Transactions SET CategoryId=(SELECT Id FROM Categories WHERE WorkspaceId={workspace}) "
            f"WHERE WorkspaceId={workspace}")
        check("Fixed category scope can use the previous approval", download(user, rid)[0] == 200)

        admin_connection = listen_for_privacy_events(admin)
        user_connection = listen_for_privacy_events(user)
        rid = submit(user)[1]["id"]
        check("Connected admin receives the queue refresh", event_at(admin_connection, admin, "ComplianceQueueChanged"))
        check("Requester receives NotificationsUpdated and can immediately read the saved notice",
              event_at(user_connection, user, "NotificationsUpdated") and
              request(notifications, user)[1][0]["msg"] == "You submitted a data export request.")
        assert decide(admin, rid, "reject")[0] == 200
        check("Requester receives a data-free decision refresh", event_at(user_connection, user, "ExportRequestsChanged"))


if __name__ == "__main__":
    main()
