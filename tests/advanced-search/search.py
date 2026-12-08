"""Run transaction search against a new disposable SQL Server database."""
import argparse
from contextlib import contextmanager
from decimal import Decimal
import json
import os
from pathlib import Path
import re
import secrets
import subprocess
import tempfile
import time
from urllib.error import HTTPError
from urllib.parse import urlencode, urlparse
from urllib.request import Request, urlopen

BACKEND = Path(__file__).resolve().parents[2] / "srcs/requirements/backend"
BASE = os.getenv("SEARCH_TEST_URL", "http://127.0.0.1:52401")
CONTAINER = os.getenv("SEARCH_SQL_CONTAINER", "nora-fintracker-sql2022")
DATABASE = "PennySearchQa_" + secrets.token_hex(6)
EVIDENCE = None


def check(caption, condition):
    print(("PASS " if condition else "FAIL ") + caption, flush=True)
    assert condition, caption


def sql(query):
    result = subprocess.run(["docker", "exec", CONTAINER, "sh", "-c",
        'export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"; exec /opt/mssql-tools18/bin/sqlcmd '
        '-S localhost -U sa -C -b -h -1 -W -s "|" -w 2048 -d "$1" -Q "$2"',
        "sql", DATABASE, "SET NOCOUNT ON; SET QUOTED_IDENTIFIER ON; " + query],
        capture_output=True, text=True, timeout=90)
    assert result.returncode == 0, "Disposable fixture SQL failed"
    return result.stdout.strip()


def request(path, token=None, data=None, method=None, binary=False):
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = "Bearer " + token
    if isinstance(data, dict):
        data = json.dumps(data, ensure_ascii=False).encode()
    req = Request(BASE + path, data=data, method=method, headers=headers)
    try:
        response = urlopen(req, timeout=45)
    except HTTPError as error:
        response = error
    with response:
        raw = response.read()
        if binary:
            return response.status, raw, len(raw)
        try:
            body = json.loads(raw)
        except (ValueError, UnicodeError):
            body = raw.decode(errors="replace")
        return response.status, body, len(raw)


@contextmanager
def server():
    assert urlparse(BASE).hostname in ("127.0.0.1", "localhost", "::1")
    db_password = subprocess.check_output(["docker", "exec", CONTAINER, "sh", "-c",
        'printf %s "$MSSQL_SA_PASSWORD"'], text=True)
    env = dict(os.environ, ASPNETCORE_URLS=BASE, ASPNETCORE_ENVIRONMENT="Production",
        Jwt__Issuer="penny-search-fixture", Jwt__Audience="penny-search-fixture",
        Jwt__Key=secrets.token_urlsafe(48), Email__SmtpHost="127.0.0.1", Email__SmtpPort="1",
        ConnectionStrings__DefaultConnection=(
            f'Server=127.0.0.1,{os.getenv("SEARCH_SQL_PORT","14333")};Database={DATABASE};'
            'User ID=sa;Password="' + db_password.replace('"', '""') + '";TrustServerCertificate=True'))
    env["Logging__LogLevel__Default"] = "Warning"
    env["Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command"] = "Information"
    migration = subprocess.run(["dotnet", "ef", "database", "update", "--no-build"],
                               env=env, cwd=BACKEND, capture_output=True, timeout=150)
    if migration.returncode != 0:
        match = re.search(rb"already (?:exists|an object named)[^\r\n]*", migration.stdout + migration.stderr)
        if match:
            print("Migration error:", match.group().decode(), flush=True)
        raise AssertionError("Disposable EF migration failed")
    with tempfile.TemporaryFile() as log:
        proc = subprocess.Popen(["dotnet", str(BACKEND / "bin/Debug/net10.0/backend.dll")],
                                cwd=BACKEND, env=env, stdout=log, stderr=log)
        try:
            for _ in range(100):
                try:
                    if request("/swagger/v1/swagger.json")[0] == 200:
                        break
                except OSError:
                    pass
                assert proc.poll() is None, "Backend exited on startup"
                time.sleep(.2)
            else:
                raise AssertionError("Backend startup timed out")
            yield log
        finally:
            proc.terminate()
            proc.wait(timeout=15)


def account():
    creds = {"email": f"advanced-search-{secrets.token_hex(10)}@example.invalid",
             "password": "Qa9!" + secrets.token_urlsafe(24)}
    assert request("/api/auth/register", data={**creds, "fullName": "Disposable Search QA"})[0] == 200
    status, session, _ = request("/api/auth/login", data=creds)
    assert status == 200
    token = session["token"]
    status, workspace, _ = request("/api/workspaces/personal", token)
    assert status == 200
    return token, workspace["id"], session["id"]


def route(workspace, suffix="transactions/search"):
    return f"/api/workspaces/{workspace}/{suffix}"


def search(workspace, token, **filters):
    return request(route(workspace) + ("?" + urlencode(filters) if filters else ""), token)


def save(name, requested_path, reply):
    if EVIDENCE:
        status, value, size = reply
        (EVIDENCE / (name + ".json")).write_text(json.dumps(
            {"request": f"GET {requested_path}", "httpStatus": status, "bodyBytes": size, "response": value},
            ensure_ascii=False, indent=2) + "\n")


def ids(reply):
    assert reply[0] == 200, reply[0]
    return [record["id"] for record in reply[1]["items"]]


def fixture(workspace, owner):
    sql(f"""
        INSERT INTO Categories(Name, WorkspaceId, CreatedByUserId) VALUES
          (N'Market', {workspace}, '{owner}'), (N'Transport', {workspace}, '{owner}'),
          (N'مستلزمات', {workspace}, '{owner}'), (N'Unused', {workspace}, '{owner}');
        DECLARE @market int = (SELECT Id FROM Categories WHERE WorkspaceId={workspace} AND Name=N'Market');
        DECLARE @transport int = (SELECT Id FROM Categories WHERE WorkspaceId={workspace} AND Name=N'Transport');
        DECLARE @arabic int = (SELECT Id FROM Categories WHERE WorkspaceId={workspace} AND Name=N'مستلزمات');
        INSERT INTO Transactions(Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId) VALUES
          (N'Alpha rent',12.34,'2025-10-01',1,@market,{workspace},'{owner}'),
          (N'Zulu salary',900.50,'2025-10-02',0,@market,{workspace},'{owner}'),
          (N'Beta taxi',12.34,'2025-10-02',1,@transport,{workspace},'{owner}'),
          (N'Alpha rent',12.34,'2025-10-02',1,@market,{workspace},'{owner}'),
          (N'Market ride 100%_[x]',3.67,'2025-11-01',1,@transport,{workspace},'{owner}'),
          (N'متجر Café & métro',0.01,'2025-10-31',1,@arabic,{workspace},'{owner}');
    """)
    return int(sql(f"SELECT Id FROM Categories WHERE WorkspaceId={workspace} AND Name=N'Market'"))


def search_checks(workspace, token, uid, other_workspace, other, other_uid):
    market = fixture(workspace, uid)
    foreign_market = fixture(other_workspace, other_uid)
    table = f"FROM Transactions WHERE WorkspaceId={workspace}"
    expected = lambda clause="": [int(value) for value in sql(f"SELECT Id {table} {clause}").splitlines()]
    first = search(workspace, token)
    save("transactions-default", route(workspace), first)
    check("Default returns the scoped financial rows, pagination and transaction DTO fields",
          ids(first) == expected("ORDER BY Date DESC,Id") and first[1]["total"] == 6 and
          first[1]["totalPages"] == 1 and first[1]["page"] == 1 and first[1]["pageSize"] == 25 and
          all(row["workspaceId"] == workspace and row["rowVersion"] and row["categoryName"]
              for row in first[1]["items"]))
    database_amounts = dict((int(row.split("|")[0]), Decimal(row.split("|")[1])) for row in
                            sql(f"SELECT Id, Amount {table}").splitlines())
    check("Search preserves exact stored cents, including 0.01",
          all(Decimal(str(row["amount"])) == database_amounts[row["id"]] for row in first[1]["items"]))
    for field in ("date", "amount", "name"):
        for direction in ("asc", "desc"):
            check(f"{field} {direction} uses SQL ordering and an ascending ID for ties",
                ids(search(workspace, token, sort=field, direction=direction)) ==
                expected(f"ORDER BY {field} {direction},Id"))
    for index, (query, predicate) in enumerate((
        (" aLPHA ", "Name=N'Alpha rent'"),
        ("  MARKET  ", f"(CategoryId={market} OR Name LIKE N'Market ride%')"),
        ("متجر", "Name LIKE N'متجر%'"),
        ("مستلز", "Amount=0.01"),
        ("CAFÉ & MÉT", "Amount=0.01"),
        ("%_[", "Amount=3.67"),
        ("z" * 100, "1=0"),
        ("' OR 1=1 --", "1=0"),
        ("no matching caption", "1=0"))):
        match = search(workspace, token, q=query)
        check(f"Literal keyword case {index+1} matches the independent expected rows",
              ids(match) == expected(f"AND {predicate} ORDER BY Date DESC,Id"))
        if index in (1, 2, 4, 5, 8):
            save(f"keyword-{index+1}", route(workspace)+"?"+urlencode({"q":query}), match)
    check("Blank search and surrounding whitespace do not change the results",
          ids(search(workspace, token, q=" " * 120)) == ids(first) and
          ids(search(workspace, token, q=" " * 100+"alpha"+" " * 100)) ==
          expected("AND Name=N'Alpha rent' ORDER BY Date DESC,Id"))
    for name, value in (("Income", 0), ("Expense", 1)):
        check(f"Type {name} maps to its stored enum",
              ids(search(workspace, token, type=name)) == expected(f"AND Type={value} ORDER BY Date DESC,Id"))
        save(f"type-{name.lower()}", route(workspace)+"?type="+name, search(workspace, token, type=name))
    for name, params, predicate in (
        ("category", {"categoryId":market}, f"CategoryId={market}"),
        ("start-inclusive", {"startDate":"2025-10-02"}, "Date>='2025-10-02'"),
        ("end-inclusive", {"endDate":"2025-10-02"}, "Date<='2025-10-02'"),
        ("exact-date", {"startDate":"2025-10-02","endDate":"2025-10-02"}, "Date='2025-10-02'")):
        result = search(workspace, token, **params)
        check(name+" uses an inclusive SQL boundary", ids(result) == expected(f"AND {predicate} ORDER BY Date DESC,Id"))
        save(name, route(workspace)+"?"+urlencode(params), result)
    combo = dict(q="  market  ",type="Expense",categoryId=market,startDate="2025-10-01",
                 endDate="2025-10-31",sort="amount",direction="desc",page=2,pageSize=1)
    reply = search(workspace, token, **combo)
    check("Combined filters, stable sort, filtered totals, and second page",
          ids(reply) == expected(f"AND CategoryId={market} AND Type=1 ORDER BY Amount DESC,Id OFFSET 1 ROWS FETCH NEXT 1 ROWS ONLY") and
          reply[1]["total"] == 2 and reply[1]["totalPages"] == 2)
    save("combined-paged", route(workspace)+"?"+urlencode(combo), reply)
    pages = [search(workspace, token, sort="amount",direction="asc",page=page,pageSize=2)
             for page in (1,2,3,4,10000)]
    check("First, middle, last, beyond-last and max page are stable",
          all(page[1]["total"] == 6 and page[1]["totalPages"] == 3 for page in pages) and
          [len(ids(page)) for page in pages] == [2,2,2,0,0] and
          sum([ids(page) for page in pages], []) == expected("ORDER BY Amount,Id"))
    none = search(workspace, token, q="absent")
    check("An empty result has zero total pages and a list", ids(none) == [] and none[1]["totalPages"] == 0)

    invalid = ({"q":"z"*101},{"type":"210"},{"type":"unknown"},{"categoryId":foreign_market},
               {"categoryId":0},{"categoryId":-1},{"categoryId":2147483647},{"startDate":"invalid"},
               {"endDate":"2025-02-29"},{"startDate":"2025-10-02","endDate":"2025-10-01"},
               {"sort":"invalid"},{"direction":"invalid"},{"page":0},{"page":-1},{"page":10001},
               {"page":2147483647},{"page":2147483648},{"pageSize":0},{"pageSize":-1},
               {"pageSize":101},{"pageSize":2147483648})
    for index, params in enumerate(invalid):
        check(f"Invalid query case {index+1} is HTTP 400", search(workspace, token, **params)[0] == 400)
    check("Anonymous and invalid credentials receive 401; nonmembers get 403 without search metadata",
          search(workspace, None, page=2)[0] == 401 and search(workspace, "invalid-token",page=2)[0] == 401 and
          (denied:=search(workspace, other, q="Market",page=2))[0] == 403 and not isinstance(denied[1], dict))
    check("Invalid and nonexistent workspace IDs cannot return results",
          all(search(invalid_id,token)[0] == 404 for invalid_id in (-1,0,2147483647)) and
          search("invalid",token)[0] in (400,404))
    org_status, organization, _ = request("/api/workspaces", token, {"name":"Shared search QA"})
    assert org_status == 201
    org = organization["id"]
    org_market = fixture(org, uid)
    check("Organization owner sees its rows and a nonmember cannot obtain filtered metadata",
          len(ids(search(org,token,categoryId=org_market))) == 3 and search(org,other,q="market",page=2)[0] == 403)
    sql(f"INSERT INTO WorkspaceMembers(WorkspaceId,UserId,Role,JoinedAt) VALUES({org},'{other_uid}',1,SYSUTCDATETIME())")
    check("Organization member sees the same workspace results",
          ids(search(org, other, q="aLPHA")) == ids(search(org, token, q="aLPHA")))
    sql(f"DELETE FROM WorkspaceMembers WHERE WorkspaceId={org} AND UserId='{other_uid}'")
    check("Removed member loses filtered access immediately",
          search(org,other,q="alpha",page=2,pageSize=1)[0] == 403)
    sql(f"UPDATE Transactions SET CategoryId={foreign_market} WHERE WorkspaceId={workspace} AND Name=N'Beta taxi'")
    corrupt = search(workspace, token)
    check("A malformed category relationship fails closed; unrelated workspace stays searchable",
          corrupt[0] == 409 and "Market" not in str(corrupt[1]) and len(ids(search(other_workspace, other))) == 6)
    sql(f"""UPDATE Transactions SET CategoryId=(SELECT Id FROM Categories WHERE WorkspaceId={workspace} AND Name=N'Transport')
            WHERE WorkspaceId={workspace} AND Name=N'Beta taxi'""")
    return market, org


def performance_checks(log, workspace, user, uid, market):
    sql(f"""
      WITH GeneratedRows AS (
        SELECT TOP (10000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS rowNo FROM sys.all_objects a CROSS JOIN sys.all_objects b
      )
      INSERT INTO Transactions(Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId)
      SELECT CONCAT(N'Performance item ',rowNo), CONVERT(decimal(18,2),(rowNo%319)/100.0),
             DATEADD(day,-(rowNo%370),CONVERT(date,'2025-12-01')), rowNo%2, {market}, {workspace}, '{uid}'
      FROM GeneratedRows;
    """)
    paths = [("date-first",dict(page=1,pageSize=25)),
             ("sorted-deep",dict(sort="amount",direction="asc",page=81,pageSize=100)),
             ("filtered-name",dict(q="performance item 9",categoryId=market,type="Expense",
                                   sort="name",direction="asc",page=5,pageSize=25))]
    measurements = []
    for title, params in paths:
        search(workspace, user, **params)
        durations = []
        offset = os.fstat(log.fileno()).st_size
        for _ in range(7):
            start = time.perf_counter()
            result = search(workspace, user, **params)
            durations.append(round((time.perf_counter() - start)*1000, 2))
        evidence = os.pread(log.fileno(), os.fstat(log.fileno()).st_size-offset, offset).decode(errors="replace")
        expected_count = int(sql(f"""SELECT COUNT(*) FROM Transactions
            WHERE WorkspaceId={workspace}""" + (" AND Name LIKE N'%performance item 9%' AND Type=1" if title=="filtered-name" else "")))
        check(f"10,006-row dataset {title} returns correct SQL totals and bounded data",
              result[0] == 200 and result[1]["total"] == expected_count and
              result[1]["totalPages"] == (expected_count+params["pageSize"]-1)//params["pageSize"] and
              len(ids(result)) == params["pageSize"])
        count = evidence.count("Executed DbCommand")
        check(f"{title} EF emits a filtered COUNT and paged SELECT without per-item queries",
              "COUNT(*)" in evidence and "FETCH NEXT" in evidence and "ORDER BY" in evidence and
              0 < count <= 7 * 7)
        path = route(workspace)+"?"+urlencode(params)
        measurements.append({"case":title,"path":path,"rows":len(ids(result)),"total":expected_count,
                "bodyBytes":result[2],"timesMs":durations,"medianMs":sorted(durations)[3],
                "sqlCommandCountOver7Requests":count})
        if EVIDENCE:
            (EVIDENCE / (title+"-ef-sql.txt")).write_text(evidence)
        save(title, path, result)
    if EVIDENCE:
        (EVIDENCE / "performance.json").write_text(json.dumps(measurements,indent=2)+"\n")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--evidence", type=Path)
    parser.add_argument("--perf", action="store_true")
    args = parser.parse_args()
    global EVIDENCE
    EVIDENCE = args.evidence
    if EVIDENCE:
        EVIDENCE.mkdir(parents=True, exist_ok=True)
    with server() as log:
        print("SQL Server collation:", sql("SELECT CAST(DATABASEPROPERTYEX(DB_NAME(),'Collation') AS nvarchar(128))"), flush=True)
        user, workspace, uid = account()
        other, other_workspace, other_uid = account()
        check("An empty personal workspace returns the same default contract",
              (empty:=search(workspace,user))[0]==200 and empty[1] == {
                  "page":1,"pageSize":25,"total":0,"totalPages":0,"items":[]})
        market, _ = search_checks(workspace, user, uid, other_workspace, other, other_uid)
        if args.perf:
            performance_checks(log, workspace, user, uid, market)


if __name__ == "__main__":
    main()
