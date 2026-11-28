"""Module 1 integration tests. Creates a fresh database per run on a local SQL Server."""
import base64
import copy
import csv
import http.client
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
from urllib.parse import urlparse
import uuid
from concurrent.futures import ThreadPoolExecutor

ROOT = Path(__file__).resolve().parents[2]
BACKEND = ROOT / "srcs/requirements/backend"
BASE = os.getenv("MODULE1_TEST_URL", "http://127.0.0.1:51925")
CONTAINER = os.getenv("MODULE1_SQL_CONTAINER", "nora-fintracker-sql2022")
DATABASE = "Module1Qa_" + uuid.uuid4().hex[:12]
LIMIT = 4 * 1024 * 1024
KEY = "Privacy__SourceNamespaceKey"
FINAL_MIGRATION = "AddExportDecisionEmails"
REQUESTS = "/api/privacy/export-requests"
QUEUE = "/api/admin/compliance/export-requests"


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


def request(path, token=None, data=None, method=None, base=None):
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = "Bearer " + token
    if isinstance(data, dict):
        data = json.dumps(data, ensure_ascii=False).encode()
    origin = base or BASE
    assert urlparse(origin).hostname in {"127.0.0.1", "localhost", "::1"}, "Use a disposable loopback server"
    req = urllib.request.Request(origin + path, data=data, method=method, headers=headers)
    try:
        res = urllib.request.urlopen(req, timeout=120, context=HTTP_CONTEXT if base else None)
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


def fixture(source="module1", full=True):
    data = dict(sourceNamespace=source, categories=[], transactions=[], savingGoals=[], budgets=[], contributions=[])
    if full:
        data.update(categories=[dict(id=1, name='Groceries عربي, "a"')], transactions=[
            dict(id=1, name=" ＝SUM(1,2)", amount=12.34, date="2025-11-15", type=1, categoryId=1)],
            savingGoals=[dict(id=1, name="Emergency", savedAmount=20, targetAmount=100)],
            budgets=[dict(id=1, categoryId=1, monthlyLimit=50, date="2025-11-01")],
            contributions=[dict(id=1, savingGoalId=1, amount=20, date="2025-11-15")])
    return data


def imp(token, data, mode="merge", keep=False, base=None):
    return request("/api/privacy/import?mode=" + mode + ("&conflictMode=keep-local" if keep else ""),
                   token, data, base=base)


def submit(token, fmt="json", purpose="financial", **scope):
    return request(REQUESTS, token, dict(format=fmt, purpose=purpose, **scope))


def decide(admin, rid, action="approve"):
    return request(f"{QUEUE}/{rid}/{action}", admin, method="POST")


def download(token, rid="", fmt="", route="/api/privacy/export", base=None):
    params = [part for part in (f"requestId={rid}" if rid else "", "format="+fmt if fmt else "") if part]
    return request(route + ("?" + "&".join(params) if params else ""), token, base=base)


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
        f'Server=127.0.0.1,{os.getenv("MODULE1_SQL_PORT", "14333")};Database={DATABASE};'
        'User ID=sa;Password="' + db_password.replace('"', '""') + '";TrustServerCertificate=True')
    env[KEY] = base64.b64encode(secrets.token_bytes(32)).decode()
    env.update(Jwt__Issuer="module1-fixture", Jwt__Audience="module1-fixture",
               Jwt__Key=secrets.token_urlsafe(48), Email__SmtpHost="127.0.0.1",
               Email__SmtpPort="1", Email__FromAddress="privacy@example.invalid",
               Email__Username="", Email__Password="")
    env["Logging__LogLevel__Default"] = "Warning"
    env["Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command"] = "Information"
    return env


def command(args, env):
    proc = subprocess.run(args, env=env, cwd=BACKEND, capture_output=True, timeout=120)
    assert proc.returncode == 0, "Database setup command failed"


from contextlib import contextmanager
import ssl
import tempfile

HTTP_CONTEXT = ssl._create_unverified_context()  # Disposable loopback certificate only.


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


def oversized(token, base=None, declared_bytes=LIMIT + 1):
    # Sending the entire oversized body can race the server's early rejection.
    target = urlparse(base or BASE)
    assert target.hostname in {"127.0.0.1", "localhost", "::1"}, "Use a disposable loopback proxy"
    connection = (http.client.HTTPSConnection(target.netloc, context=HTTP_CONTEXT, timeout=15)
                  if target.scheme == "https" else http.client.HTTPConnection(target.netloc, timeout=15))
    try:
        connection.putrequest("POST", "/api/privacy/import?mode=replace")
        connection.putheader("Authorization", "Bearer " + token)
        connection.putheader("Content-Type", "application/json")
        connection.putheader("Content-Length", str(declared_bytes))
        connection.endheaders()
        return connection.getresponse().status
    finally:
        connection.close()


def capacity(proc, log, admin):
    source = fixture("module1-capacity")
    seed = copy.deepcopy(source)
    source["categories"] = [dict(seed["categories"][0], id=i, name=f"Category {i}") for i in range(1, 1001)]
    source["savingGoals"] = [dict(seed["savingGoals"][0], id=i, name=f"Goal {i}") for i in range(1, 1001)]
    source["transactions"] = [dict(seed["transactions"][0], id=i, categoryId=(i-1)%1000+1) for i in range(1, 6001)]
    source["budgets"] = [dict(seed["budgets"][0], id=i, categoryId=i) for i in range(1, 1001)]
    source["contributions"] = [dict(seed["contributions"][0], id=i, savingGoalId=i) for i in range(1, 1001)]
    payload = json.dumps(source, ensure_ascii=False, separators=(",", ":")).encode()
    payload += b" " * (LIMIT - len(payload))
    assert len(payload) == LIMIT
    token, workspace, uid, _ = account()
    for label, mode, expected in (("first Merge", "merge", 10000), ("replayed Merge", "merge", 0),
                                  ("Replace", "replace", 10000)):
        offset = os.fstat(log.fileno()).st_size
        rss = []
        stop = threading.Event()
        def sample():
            while not stop.is_set():
                try:
                    status = Path(f"/proc/{proc.pid}/status").read_text()
                    rss.append(int(next(n.split()[1] for n in status.splitlines() if n.startswith("VmRSS:"))))
                except (OSError, StopIteration):
                    return
                stop.wait(.025)
        sampler = threading.Thread(target=sample)
        sampler.start()
        start = time.perf_counter()
        try:
            proxy = os.getenv("MODULE1_TEST_PROXY") if label == "first Merge" else None
            result = imp(token, payload, mode, base=proxy)
        finally:
            stop.set()
            sampler.join()
        elapsed = time.perf_counter() - start
        end = os.fstat(log.fileno()).st_size
        commands = os.pread(log.fileno(), end-offset, offset).count(b"Executed DbCommand")
        check(f"{label} accepts 4 MiB and 10,000 records", result[0] == 200 and
              result[1]["imported"] == expected and result[1]["skipped"] == (0 if expected else 10000))
        print(f"METRIC {label}{' via HTTPS' if proxy else ''}: {elapsed:.3f}s, {commands} EF commands, peak RSS {max(rss, default=0)/1024:.1f} MiB", flush=True)
        check(label + " persisted all mappings and verified rows", count("ImportedRecordMappings", f"UserId='{uid}'") == 10000 and
              count("Transactions", f"WorkspaceId={workspace}") == 6000 and
              count("SavingGoals", f"WorkspaceId={workspace} AND SavedAmount=20") == 1000 and
              count("SavingGoalContributions", f"SavingGoalId IN (SELECT Id FROM SavingGoals WHERE WorkspaceId={workspace})") == 1000 and
              count("Categories", f"WorkspaceId={workspace}") == 1000 and count("Budgets", f"WorkspaceId={workspace}") == 1000)
    check("Maximum record-count export has all five collections", (result := exported(token, admin))[0] == 200 and
          len(result[1]["transactions"]) == 6000 and len(result[1]["contributions"]) == 1000)
    over = copy.deepcopy(source)
    over["categories"].append(dict(id=12345, name="Overflow"))
    check("10,001 rows and 4 MiB plus one byte are rejected", imp(token, over)[0] == 400 and oversized(token) == 413)
    populated, populated_ws, populated_uid, _ = account()
    assert imp(populated, dict(fixture("preserved-local",False), categories=[dict(id=1,name="Independent local")]))[0] == 200
    start = time.perf_counter()
    result = imp(populated, payload)
    print(f"METRIC populated Merge: {time.perf_counter()-start:.3f}s",flush=True)
    check("Populated Merge accepts 4 MiB and 10,000 records and preserves an independent local category",
          result[0] == 200 and result[1]["imported"] == 10000 and
          count("ImportedRecordMappings", f"UserId='{populated_uid}'") == 10001 and
          count("Categories", f"WorkspaceId={populated_ws} AND Name='Independent local'") == 1 and
          count("Transactions", f"WorkspaceId={populated_ws}") == 6000)
    check("Export refuses an oversized workspace and keeps its approval unused",
          (rid := approved(populated,admin)) and download(populated,rid)[0] == 409 and
          count("ExportRequests", f"Id='{rid}' AND DownloadedAt IS NULL") == 1)
    stock = os.getenv("MODULE1_TEST_STOCK_PROXY")
    if stock:
        check("Stock Nginx limit blocks valid 4 MiB uploads", oversized(token, base=stock, declared_bytes=LIMIT) == 413)
    base = os.getenv("MODULE1_TEST_PROXY")
    if base:
        check("HTTPS proxy defaults preserve approved download headers", (result := download(token, approved(token, admin), base=base))[0] == 200
              and result[2]["Content-Disposition"].startswith("attachment;"))
        check("HTTPS proxy accepts 4 MiB and rejects an oversized body", imp(token, payload, "replace", base=base)[0] == 200
              and oversized(token, base=base) == 413)

def workflow(admin):
    a, aw, ai, _ = account()
    b, bw, bi, _ = account()
    check("Anonymous approval hub negotiation is denied", request("/api/privacy/events/negotiate?negotiateVersion=1",
          method="POST")[0] == 401)
    check("Authorized approval hub uses bearer long polling", any(row["transport"] == "LongPolling" for row in
          request("/api/privacy/events/negotiate?negotiateVersion=1",a,method="POST")[1]["availableTransports"]))
    check("Anonymous financial export and import denied", request("/api/privacy/export")[0] == 401 and imp(None, b"{}")[0] == 401)
    check("Empty approved export has all five collections", (report := exported(a, admin))[0] == 200 and
          all(report[1][key] == [] for key in ("transactions","categories","savingGoals","budgets","contributions")))
    check("Direct download requires approval", download(a)[0] == 403 and download(a, fmt="csv")[0] == 403)
    status, body, *_ = submit(a)
    assert status == 201
    rid = body["id"]
    check("Offline queue and requester history persist before any hub connection",
          any(row["id"] == rid and row["status"] == "pending" for row in request(QUEUE, admin)[1]) and
          any(row["id"] == rid for row in request(REQUESTS, a)[1]) and
          count("ExportRequests", f"Id='{rid}' AND WorkspaceId={aw}") == 1)
    check("Pending request is gated and cannot be duplicated", download(a, rid)[0] == 403 and submit(a)[0] == 409)
    check("Unauthorized decisions are denied", decide(a, rid)[0] == 403 and request(QUEUE, a)[0] == 403)
    answers = race(lambda: decide(admin, rid), lambda: decide(admin, rid, "reject"))
    check("Exactly one concurrent administrator decision is persisted", sorted(a[0] for a in answers) == [200,409])
    if next(result[1]["status"] for result in answers if result[0] == 200) == "rejected":
        check("Rejected request cannot download", download(a, rid)[0] == 403)
        rid = approved(a, admin)
    check("Report bound to requester, format, purpose and current role", download(b, rid)[0] == 404 and
          download(a, rid, "csv")[0] == 400 and download(a, rid, route="/api/privacy/personal-data")[0] == 404 and
          download(admin, rid)[0] == 403)
    sql(f"UPDATE Workspaces SET Type=1 WHERE Id={aw}")
    check("Changed workspace access denies generation without consuming approval", download(a, rid)[0] == 404 and
          count("ExportRequests", f"Id='{rid}' AND DownloadedAt IS NULL") == 1)
    sql(f"UPDATE Workspaces SET Type=0 WHERE Id={aw}")
    answers = race(lambda: download(a, rid), lambda: download(a, rid))
    check("Single download under concurrency and replay denial", sorted(a[0] for a in answers) == [200,403]
          and download(a, rid)[0] == 403)
    rejected = submit(a)[1]["id"]
    assert decide(admin, rejected, "reject")[0] == 200
    check("Rejection denial", download(a, rejected)[0] == 403)
    rid = approved(a, admin)
    assert decide(admin, rid, "revoke")[0] == 200
    check("Revoked download denied", download(a, rid)[0] == 403)
    rid = approved(a, admin)
    sql(f"UPDATE ExportRequests SET ExpiresAt=DATEADD(minute,-1,SYSUTCDATETIME()) WHERE Id='{rid}'")
    check("Expired download denied", download(a, rid)[0] == 403)

    payload = fixture()
    invalid = {
        "malformed JSON": b"{",
        "duplicate properties": b'{"SourceNamespace":"a","sourceNamespace":"b"}',
        "missing properties": {"categories": []},
        "missing collections": {"sourceNamespace": "valid"},
        "invalid amount type": dict(payload, transactions=[dict(payload["transactions"][0], amount="12.34")]),
        "invalid precision": dict(payload, transactions=[dict(payload["transactions"][0], amount=0.001)]),
        "raw precision rounded by decimal deserialization":
            json.dumps(payload).encode().replace(b"12.34", b"12.340000000000000000000000000001"),
        "amount above decimal limit": dict(payload, transactions=[dict(payload["transactions"][0], amount=10**16)]),
        "invalid date": dict(payload, transactions=[dict(payload["transactions"][0], date="2025-02-30")]),
        "future transaction date": dict(payload, transactions=[dict(payload["transactions"][0], date="2099-01-01")]),
        "invalid enum": dict(payload, transactions=[dict(payload["transactions"][0], type=99)]),
        "overlength stored category": dict(payload, categories=[dict(payload["categories"][0], name="a"+" "*450)]),
        "duplicate ID": dict(payload, transactions=payload["transactions"]*2),
        "duplicate name": dict(payload, categories=payload["categories"]+[dict(payload["categories"][0], id=2)]),
        "orphan transaction category": dict(payload, transactions=[dict(payload["transactions"][0], categoryId=212)]),
        "orphan saving goal": dict(payload, contributions=[dict(payload["contributions"][0], savingGoalId=3)]),
        "unsupported namespace": dict(payload, sourceNamespace="hmac-v1:bad"),
        "saving balance above target": dict(payload, savingGoals=[dict(payload["savingGoals"][0], savedAmount=110)]),
        "contributions above saving balance": dict(payload, savingGoals=[dict(payload["savingGoals"][0], savedAmount=10)]),
    }
    for name, bad in invalid.items():
        check("Validation rejects " + name, imp(a, bad)[0] == 400)
    check("Unknown mode and Replace conflict option rejected", imp(a, payload, "unknown")[0] == 400 and
          imp(a, payload, "replace", True)[0] == 400 and count("ImportedRecordMappings", f"UserId='{ai}'") == 0)

    format_user, format_workspace, format_id, _ = account()
    exact = json.dumps(fixture("exact-numeric-format")).encode().replace(b"12.34", b"1234000e-5")
    check("Exact cent values with an exponent and trailing zeroes remain compatible",
          imp(format_user, exact)[0] == 200 and
          count("Transactions", f"WorkspaceId={format_workspace} AND Amount=12.34") == 1)
    if sql("SELECT CASE WHEN N'AB'=N'ＡＢ' THEN 1 ELSE 0 END") == "1":
        base = fixture("category-base", False)
        base["categories"] = [dict(id=1,name="AB")]
        assert imp(format_user,base)[0] == 200
        alias = fixture("category-alias", False)
        alias["categories"] = [dict(id=1,name="AB"),dict(id=2,name="ＡＢ")]
        check("A backup cannot alias two categories onto one SQL collation match",
              imp(format_user,alias)[0] == 409 and
              count("Categories",f"WorkspaceId={format_workspace}") == 2 and
              count("ImportedRecordMappings",f"UserId='{format_id}'") == 6)
    check("Merge first import and replay", imp(a,payload)[1]["imported"] == 5 and imp(a,payload)[1]["skipped"] == 5)
    (status, backup, headers, raw) = exported(a, admin)
    check("Deterministic export includes names intact and relationship IDs", status == 200 and
          raw == exported(a, admin)[3] and headers["Cache-Control"] == "no-store" and
          headers["Content-Type"] == "application/json" and "my-financial-data.json" in headers["Content-Disposition"] and
          backup["transactions"][0]["Name"] == payload["transactions"][0]["name"] and
          backup["categories"][0]["Name"] == payload["categories"][0]["name"] and
          backup["transactions"][0]["CategoryId"] == backup["categories"][0]["Id"] and
          backup["contributions"][0]["SavingGoalId"] == backup["savingGoals"][0]["Id"] and
          "PasswordHash" not in raw.decode() and "SecurityStamp" not in raw.decode())
    status, _, headers, raw = exported(a, admin, "csv")
    csv_rows = list(csv.DictReader(io.StringIO(raw.decode())))
    check("CSV escapes spreadsheet formulas and round-trips multilingual cell text",
          status == 200 and "my-financial-data.csv" in headers["Content-Disposition"] and
          headers["Content-Type"].startswith("text/csv") and len(csv_rows) == 5 and
          next(row for row in csv_rows if row["record_type"] == "transaction")["name"].startswith("' ＝") and
          next(row for row in csv_rows if row["record_type"] == "category")["name"] == payload["categories"][0]["name"])
    check("Export restores and case-variant self Merge is denied",
          imp(b, backup, "replace")[0] == 200 and imp(a,dict(backup,sourceNamespace=backup["sourceNamespace"].upper()))[0] == 409 and
          count("ImportedRecordMappings",f"UserId='{bi}'") == 5)

    new = copy.deepcopy(payload)
    new["transactions"][0]["amount"] = 24.95
    sql(f"UPDATE Transactions SET Amount=22.22 WHERE WorkspaceId={aw}")
    check("Changed source and locally edited record require explicit keep-local",
          imp(a,new)[0] == 409 and imp(a,new,keep=True)[0] == 200 and
          count("Transactions", f"WorkspaceId={aw} AND Amount=22.22") == 1)
    inc = copy.deepcopy(payload)
    inc["savingGoals"][0]["savedAmount"] = 27
    inc["contributions"].append(dict(inc["contributions"][0], id=2, amount=7))
    goal = backup["savingGoals"][0]["Id"]
    reply = request(f"/api/workspaces/{aw}/saving-goals/{goal}/contributions", a,
        dict(amount=3,date="2025-11-16",timeZoneId="UTC"))
    assert reply[0] == 201, reply[0]
    answers = race(lambda: imp(a,inc),lambda: imp(a,inc))
    check("Concurrent incremental Merge applies delta once and preserves local contributions",
          sorted(reply[0] for reply in answers) in ([200,200],[200,409]) and imp(a,inc)[0] == 200 and
          count("SavingGoals", f"Id={goal} AND SavedAmount=30") == 1 and
          count("SavingGoalContributions", f"SavingGoalId={goal}") == 3)
    sql(f"DELETE FROM Transactions WHERE WorkspaceId={aw}")
    check("Deleted destination stays absent", imp(a, inc, keep=True)[0] == 409 and
          count("Transactions", f"WorkspaceId={aw}") == 0)
    check("Independent namespace still imports independent records",
          imp(a, dict(fixture("independent", False), categories=[dict(id=2,name="Independent")]))[0] == 200 and
          count("Categories", f"WorkspaceId={aw} AND Name='Independent'") == 1)

    rid = approved(b,admin)
    category = int(sql(f"SELECT Id FROM Categories WHERE WorkspaceId={aw} AND Name='Independent'"))
    tx_category = int(sql(f"SELECT CategoryId FROM Transactions WHERE WorkspaceId={bw}"))
    sql(f"UPDATE Transactions SET CategoryId={category} WHERE WorkspaceId={bw}")
    check("Invalid cross-workspace relationships refuse export without consuming approval and block Replace of dependency",
          download(b,rid)[0] == 409 and count("ExportRequests", f"Id='{rid}' AND DownloadedAt IS NULL") == 1
          and imp(a,fixture("replace-dependency"),"replace")[0] == 409)
    sql(f"UPDATE Transactions SET CategoryId={tx_category} WHERE WorkspaceId={bw}")
    check("Repaired data can use the same approval", download(b,rid)[0] == 200)
    if sql("SELECT CASE WHEN N'A'=N'Ａ' THEN 1 ELSE 0 END") == "1":
        bad = fixture("rollback-after-deletes")
        bad["savingGoals"][0]["name"] = "A"
        bad["savingGoals"].append(dict(bad["savingGoals"][0],id=2,name="Ａ"))
        check("Provider failure after Replace deletes rolls back finance and mappings",
              imp(b,bad,"replace")[0] == 409 and count("Transactions",f"WorkspaceId={bw}") == 1 and
              count("ImportedRecordMappings",f"UserId='{bi}'") == 5)
    else:
        print("BLOCKED SQL uniqueness rollback fixture under this collation",flush=True)

    # The same personal workspace cannot end up with mixed generations.
    rid = approved(b,admin)
    other = fixture("replacement")
    other["transactions"][0]["amount"] = 40
    replace, read = race(lambda: imp(b,other,"replace"),lambda: download(b,rid))
    check("Concurrent Export and Replace yield a complete snapshot or controlled conflict",
          replace[0] in (200,409) and read[0] in (200,409) and
          (read[0] != 200 or read[1]["transactions"][0]["Amount"] in (12.34,40)))
    replace, merge = race(lambda: imp(b,other,"replace"),lambda: imp(b,other))
    check("Concurrent Replace and Merge never duplicate data", all(r[0] in (200,409) for r in (replace,merge)) and
          count("Transactions",f"WorkspaceId={bw}") == 1 and count("ImportedRecordMappings",f"UserId='{bi}'") == 5)
    check("Empty Replace removes only caller data and mappings", imp(b,fixture("empty",False),"replace")[0] == 200 and
          count("ImportedRecordMappings",f"UserId='{bi}'") == 0 and count("Transactions",f"WorkspaceId={bw}") == 0 and
          count("SavingGoals",f"WorkspaceId={aw}") == 1)


if __name__ == "__main__":
    env = setup()
    command(["dotnet","ef","database","update",FINAL_MIGRATION,"--no-build"],env)
    command(["dotnet","bin/Debug/net10.0/backend.dll","--backfill-backup-namespaces"],env)
    with api(env) as (proc, log):
        admin, _ = administrator()
        workflow(admin)
        if os.getenv("MODULE1_WORKFLOW_ONLY") != "1":
            capacity(proc, log, admin)
