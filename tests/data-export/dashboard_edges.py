"""Exercise Dashboard edge cases and inspect actual report files on SQL Server."""

import base64
import csv
from concurrent.futures import ThreadPoolExecutor
from datetime import date, timedelta
from decimal import Decimal, ROUND_HALF_UP
import hashlib
import hmac
import io
import json
import os
from pathlib import Path
import re
import subprocess
import time

import run as qa


FINANCIAL_ROWS = (
    ("2024-02-28", 0, "100.03", "Food"),
    ("2024-02-29", 1, "0.01", "Food"),
    ("2024-02-29", 1, "0.01", "Transport"),
    ("2024-02-29", 1, "0.01", "Books"),
    ("2024-02-29", 0, "12.07", "Food"),
    ("2024-03-02", 1, "10.20", "Transport"),
    ("2024-03-03", 1, "8.01", "Transport"),
    ("2024-03-04", 0, "11.95", "Books"),
    ("2024-12-31", 1, "1.03", "Food"),
    ("2025-01-01", 0, "30.50", "Food"),
)
ARABIC = "مصروفات السفر"
MULTILINGUAL = "Café français, 明細"
LONG = "W" * 261 + " LongEndMarker"
FORMULA = '=SUM(1,2) "Quotes"\nSecond line'


def fixture_sql(text):
    return "N'" + text.replace("'", "''") + "'"


def report(workspace, start, end):
    return f"/api/workspaces/{workspace}/dashboard/report?startDate={start}&endDate={end}"


def amount(value):
    return Decimal(str(value))


def pdf_text(content):
    return subprocess.run(["pdftotext", "-layout", "-", "-"], input=content,
                          check=True, capture_output=True).stdout.decode()


def save_evidence(name, content):
    directory = os.environ.get("DASHBOARD_EVIDENCE")
    if directory:
        Path(directory).mkdir(parents=True, exist_ok=True)
        (Path(directory) / name).write_bytes(content)


def seed(workspace, uid, token):
    for name in ("Food", "Transport", "Books", "Unused", LONG, ARABIC, MULTILINGUAL, FORMULA):
        qa.sql("INSERT INTO Categories (Name, WorkspaceId, CreatedByUserId) "
               f"VALUES ({fixture_sql(name)}, {workspace}, '{uid}')")
    records = ",".join(f"('{day}',{kind},{value},{fixture_sql(label)})" for day, kind, value, label in FINANCIAL_ROWS)
    qa.sql(f"""
        INSERT INTO Transactions (Name, Amount, Date, Type, CategoryId, WorkspaceId, CreatedByUserId)
        SELECT N'Analytics fixture', r.Amount, r.Day, r.Kind, c.Id, {workspace}, '{uid}'
        FROM (VALUES {records}) r(Day, Kind, Amount, Label)
        JOIN Categories c ON c.WorkspaceId={workspace} AND c.Name=r.Label;
    """)
    return {item["name"]: item["categoryId"] for item in
            qa.request(report(workspace, "2024-02-29", "2024-03-04"), token)[1]["categoryOptions"]}


def expected_flows(start, end, category=None):
    records = ((date.fromisoformat(day), kind, Decimal(value), label) for day, kind, value, label in FINANCIAL_ROWS)
    ledger = [(day, kind, value) for day, kind, value, label in records if category is None or category == label]
    opening = sum((value if kind == 0 else -value for day, kind, value in ledger if day < start), Decimal(0))
    income = sum((value for day, kind, value in ledger if kind == 0 and start <= day <= end), Decimal(0))
    expense = sum((value for day, kind, value in ledger if kind == 1 and start <= day <= end), Decimal(0))
    return opening, income, expense


def compare_periods(token, workspace, start, end, grouping, category=None):
    status, data, _, _ = qa.request(report(workspace, start, end), token)
    assert status == 200
    start, end = date.fromisoformat(start), date.fromisoformat(end)
    open_balance, income, expense = expected_flows(start, end, category)
    assert (amount(data["openingBalance"]), amount(data["income"]), amount(data["expense"])) == (open_balance, income, expense)
    assert data["granularity"] == grouping
    assert amount(data["balance"]) == open_balance + income - expense
    next_start = start
    for period, point in zip(data["incomeVsExpenses"], data["runningBalance"], strict=True):
        low, high = (date.fromisoformat(period[key]) for key in ("startDate", "endDate"))
        assert low == next_start < high + timedelta(days=1) and high <= end
        if high < end:
            assert (grouping == "day" and low == high or grouping == "week" and high.weekday() == 6 or
                    grouping == "month" and (high + timedelta(days=1)).day == 1)
        opening, expected_income, expected_expense = expected_flows(low, high, category)
        assert (amount(period["income"]), amount(period["expense"])) == (expected_income, expected_expense)
        assert point["date"] == high.isoformat()
        assert amount(point["balance"]) == opening + expected_income - expected_expense
        next_start = high + timedelta(days=1)
    return next_start == end + timedelta(days=1)


def expired_jwt(env, uid):
    def encode(value):
        return base64.urlsafe_b64encode(value).rstrip(b"=")
    header = encode(b'{"alg":"HS256","typ":"JWT"}')
    claims = encode(json.dumps({"sub": uid, "iss": env["Jwt__Issuer"], "aud": env["Jwt__Audience"],
                                "exp": int(time.time()) - 3600}).encode())
    unsigned = header + b"." + claims
    signature = encode(hmac.digest(env["Jwt__Key"].encode(), unsigned, hashlib.sha256))
    return (unsigned + b"." + signature).decode()


def verify_auth_and_filters(env, token, workspace, uid, ids):
    stranger, stranger_workspace, stranger_id, _ = qa.account()
    unknown = report(workspace, "2024-02-29", "2024-03-04")
    empty_name = ids["Unused"]
    invalid = [f"/api/workspaces/{workspace}/dashboard/report?startDate=2024-01-01",
               f"/api/workspaces/{workspace}/dashboard/report?endDate=2024-02-29",
               unknown.replace("2024-02-29", "2025-02-29"),
               unknown.replace("2024-02-29", "2024-03-05"),
               unknown + "&categoryId=2147483647", unknown + "&categoryId=1%20OR%201%3D1",
               unknown + "&format=xml"]
    qa.check("EDGE01 Missing, invalid, manipulated, reversed and unknown filters return 400",
             all(qa.request(url, token)[0] == 400 for url in invalid))
    quiet = qa.request(unknown + f"&categoryId={empty_name}", token)[1]
    qa.check("EDGE02 An unused category gives empty activity without hiding workspace balances",
             quiet["income"] == quiet["expense"] == quiet["balance"] == 0
             and quiet["activityInsights"]["transactionCount"] == 0
             and quiet["expensesByCategory"] == [] and amount(quiet["workspaceBalance"]) == Decimal("105.81"))
    qa.check("EDGE03 Anonymous, invalid and expired bearer tokens cannot access any format",
             all(qa.request(unknown + "&format=" + fmt, bad_token)[0] == 401
                 for fmt in ("json", "csv", "pdf")
                 for bad_token in (None, "invalid", expired_jwt(env, uid))))
    created = qa.request("/api/workspaces", token, {"name": "Dashboard permissions"})
    assert created[0] == 201
    org = created[1]["id"]
    target = report(org, "2024-02-29", "2024-03-04")
    qa.check("EDGE04 Private workspaces, unrelated organizations and nonexistent workspace IDs are isolated",
             qa.request(unknown, stranger)[0] == qa.request(target, stranger)[0] == 403
             and qa.request(report(2147483647, "2024-02-29", "2024-03-04"), token)[0] == 404)
    qa.sql(f"INSERT INTO WorkspaceMembers(WorkspaceId,UserId,Role,JoinedAt) VALUES({org},'{stranger_id}',1,SYSUTCDATETIME())")
    assert qa.request(target, stranger)[0] == 200
    qa.sql(f"DELETE FROM WorkspaceMembers WHERE WorkspaceId={org} AND UserId='{stranger_id}'")
    denied = qa.request(target, stranger)[0] == 403
    qa.sql(f"DELETE FROM Workspaces WHERE Id={stranger_workspace}; DELETE FROM AspNetUsers WHERE Id='{stranger_id}'")
    qa.check("EDGE05 A removed member and a deleted account lose Dashboard access",
             denied and qa.request(target, stranger)[0] == 401)


def verify_files(token, workspace, uid, ids):
    for label, value in ((LONG, "2.50"), (ARABIC, "3.75"), (MULTILINGUAL, "4.50"), (FORMULA, "5.25")):
        qa.sql("INSERT INTO Transactions(Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId) "
               f"VALUES(N'File fixture',{value},'2025-01-03',1,{ids[label]},{workspace},'{uid}')")
    url = report(workspace, "2025-01-03", "2025-01-03")
    statuses = {fmt: qa.request(url + "&format=" + fmt, token) for fmt in ("csv", "pdf")}
    csv_status, _, csv_headers, csv_bytes = statuses["csv"]
    pdf_status, _, pdf_headers, pdf_bytes = statuses["pdf"]
    save_evidence("dashboard-multilingual.csv", csv_bytes)
    save_evidence("dashboard-multilingual.pdf", pdf_bytes)
    qa.check("EDGE11 PDF and CSV send the expected MIME types, download names and no-store",
             csv_status == pdf_status == 200 and csv_headers["Content-Type"] == "text/csv; charset=utf-8"
             and pdf_headers["Content-Type"] == "application/pdf" and
             all(f"dashboard-report.{fmt}" in headers["Content-Disposition"] and headers["Cache-Control"] == "no-store"
                 for fmt, headers in (("csv", csv_headers), ("pdf", pdf_headers))))
    rows = list(csv.DictReader(io.StringIO(csv_bytes.decode(), newline="")))
    expected_csv = {LONG: "2.50", ARABIC: "3.75", MULTILINGUAL: "4.50", "'" + FORMULA: "5.25"}
    qa.check("EDGE12 CSV preserves commas, quotes, newlines and Unicode and neutralizes spreadsheet formulas",
             {row["label"]: row["amount"] for row in rows if row["section"] == "expense_category"} == expected_csv)
    extracted = pdf_text(pdf_bytes)
    compact = re.sub(r"\s+", "", extracted)
    qa.check("EDGE13 Actual PDF contains glyphs for French, Arabic and CJK plus the full long category label",
             "Café français" in extracted and "明細" in extracted
             and (ARABIC.replace(" ", "") in compact or ARABIC.replace(" ", "")[::-1] in compact)
             and "W" * 261 + "LongEndMarker" in compact)
    empty = report(workspace, "2026-01-01", "2026-01-01") + f"&categoryId={ids['Unused']}"
    unused_pdf = qa.request(empty + "&format=pdf", token)
    unused_rows = list(csv.DictReader(io.StringIO(qa.request(empty + "&format=csv", token)[3].decode())))
    qa.check("EDGE14 Empty filtered PDF and CSV retain the category name and zero amounts",
             unused_pdf[0] == 200 and "Unused" in pdf_text(unused_pdf[3])
             and any(row["section"] == "filter" and row["label"] == "Unused" for row in unused_rows)
             and any(row["section"] == "summary" and amount(row["expenses"] or 0) == 0 for row in unused_rows))


def verify_csv_formula_guards():
    token, workspace, uid, _ = qa.account()
    qa.csv_formula_fixture(workspace, uid)
    day = "2025-01-06"
    qa.sql(f"""
        INSERT INTO Transactions(Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId)
        SELECT N'CSV formula fixture',1.23,'{day}',1,Id,{workspace},'{uid}'
        FROM Categories WHERE WorkspaceId={workspace};
    """)
    path = report(workspace, day, day)
    result, json_report, _, _ = qa.request(path, token)
    status, _, _, raw = qa.request(path + "&format=csv", token)
    rows = list(csv.DictReader(io.StringIO(raw.decode(), newline="")))
    categories = [row for row in rows if row["section"] == "expense_category"]
    expected = {"'" + label: Decimal("1.23") for label, _ in qa.CSV_FORMULA_CASES}
    report_row = next(row for row in rows if row["section"] == "summary" and row["label"] == "report")
    qa.check("EDGE21 Dashboard CSV guards ASCII, full-width formulas and raw controls without changing totals",
             result == status == 200 and len(categories) == len(expected) and
             {row["label"]: amount(row["amount"]) for row in categories} == expected and
             amount(report_row["expenses"]) == amount(json_report["expense"]) == sum(expected.values()) and
             {row["name"] for row in json_report["expensesByCategory"]} ==
             {label for label, _ in qa.CSV_FORMULA_CASES})


def verify_pdf_fallback_and_overflow(token, workspace, uid):
    for label, fixture_date in (("LineStart" + "\n" * 85 + "LineEnd", "2025-01-04"),
                                ("Unsupported glyph " + chr(0x10FFFD), "2025-01-05")):
        qa.sql(f"""
            INSERT INTO Categories(Name,WorkspaceId,CreatedByUserId) VALUES({fixture_sql(label)},{workspace},'{uid}');
            DECLARE @category int=SCOPE_IDENTITY();
            INSERT INTO Transactions(Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId)
            VALUES(N'Rendering fixture',0.01,'{fixture_date}',1,@category,{workspace},'{uid}');
        """)
    deep = qa.request(report(workspace, "2025-01-04", "2025-01-04") + "&format=pdf", token)
    deep_text = pdf_text(deep[3]) if deep[0] == 200 else ""
    qa.check("EDGE18 A multiline category that exceeds a page is preserved across pages",
             deep[0] == 200 and "LineStart" in deep_text and "LineEnd" in deep_text
             and deep_text.count("\f") >= 2)
    url = report(workspace, "2025-01-05", "2025-01-05")
    unsupported = qa.request(url + "&format=pdf", token)
    csv_status, _, _, csv_data = qa.request(url + "&format=csv", token)
    qa.check("EDGE19 Unrenderable PDF text returns 422 while CSV preserves the original category",
             unsupported[0] == 422 and csv_status == 200 and chr(0x10FFFD) in csv_data.decode())


def verify_large_and_concurrent(token, uid, process, database_log):
    status, organization, _, _ = qa.request("/api/workspaces", token, {"name": "Dashboard load"})
    assert status == 201
    org = organization["id"]
    qa.sql(f"""
        INSERT INTO Categories(Name,WorkspaceId,CreatedByUserId)
        SELECT CONCAT(N'Load category ',k),{org},'{uid}' FROM
          (SELECT TOP (73) ROW_NUMBER() OVER (ORDER BY object_id) AS k FROM sys.all_objects) input;
        INSERT INTO Transactions(Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId)
        SELECT N'Load test', CASE WHEN n % 2=0 THEN 0.23 ELSE 0.11 END,
               DATEADD(day,(n-1)%3661,CONVERT(date,'2016-01-01')), n%2,
               blocks.Id,{org},'{uid}'
        FROM (SELECT TOP (24000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
              FROM sys.all_objects a CROSS JOIN sys.all_objects b) numbers
        JOIN (SELECT Id, ROW_NUMBER() OVER (ORDER BY Id) AS k FROM Categories WHERE WorkspaceId={org}) blocks
          ON blocks.k=(n/2)%73+1;
    """)
    start = date(2016, 1, 1)
    end = start + timedelta(days=3660)
    url = report(org, start, end)
    log_offset = os.fstat(database_log.fileno()).st_size
    begin = time.monotonic()
    status, data, _, _ = qa.request(url, token)
    elapsed = time.monotonic() - begin
    log_size = os.fstat(database_log.fileno()).st_size
    commands = os.pread(database_log.fileno(), log_size - log_offset, log_offset).count(b"Executed DbCommand")
    rss = next((line for line in Path(f"/proc/{process.pid}/status").read_text().splitlines()
                if line.startswith("VmRSS:")), "")
    qa.check("EDGE20 The largest-range JSON report uses bounded aggregate queries",
             0 < commands <= 10)
    print(f"EVIDENCE {commands} SQL commands; {rss}", flush=True)
    print(f"EVIDENCE 24000 transactions / 73 categories, {elapsed:.3f}s JSON", flush=True)
    qa.check("EDGE15 Maximum date span works with 24,000 transactions and rejects one extra day",
             status == 200 and data["granularity"] == "month" and
             data["activityInsights"]["transactionCount"] == 24000 and data["activityInsights"]["categoryCount"] == 73 and
             amount(data["income"]) == Decimal("2760.00") and amount(data["expense"]) == Decimal("1320.00") and
             amount(data["balance"]) == Decimal("1440.00") and
             qa.request(report(org, start, end + timedelta(days=1)), token)[0] == 400)
    with ThreadPoolExecutor(max_workers=4) as pool:
        downloads = list(pool.map(lambda fmt: qa.request(url + f"&format={fmt}", token), ("pdf", "csv", "pdf", "csv")))
    assert all(result[0] == 200 for result in downloads)
    pdf = downloads[0][3]
    save_evidence("dashboard-large.pdf", pdf)
    save_evidence("dashboard-large.csv", downloads[1][3])
    info = subprocess.run(["pdfinfo", "-"], input=pdf, capture_output=True, check=True).stdout.decode()
    pages = int(re.search(r"^Pages:\s+(\d+)", info, flags=re.M)[1])
    large_csv = list(csv.DictReader(io.StringIO(downloads[1][3].decode())))
    print(f"EVIDENCE {pages} pages, PDF {len(pdf)} bytes; CSV {len(downloads[1][3])} bytes", flush=True)
    rendered = pdf_text(pdf)
    qa.check("EDGE16 Parallel exports preserve complete chart/category sections and paginate correctly",
             pages > 2 and all(f"Load category {i}\n" in rendered for i in (1, 73)) and
             len([row for row in large_csv if row["section"] == "expense_category"]) == 73 and
             len([row for row in large_csv if row["section"] == "period"]) == len(data["incomeVsExpenses"]))

    row_ids = qa.sql(f"SELECT TOP (1) Id FROM Categories WHERE WorkspaceId={org}")
    qa.sql(f"""
        INSERT INTO Transactions(Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId)
        VALUES(N'Atomic fixture',10,'2040-01-01',0,{row_ids},{org},'{uid}'),
              (N'Atomic fixture',10,'2040-01-01',1,{row_ids},{org},'{uid}');
    """)
    snapshot_url = report(org, "2040-01-01", "2040-01-01")
    def update():
        qa.sql(f"""
            DECLARE @n int=0; WHILE @n < 30 BEGIN
                UPDATE Transactions SET Amount=CASE WHEN Amount=10 THEN 40 ELSE 10 END
                WHERE WorkspaceId={org} AND Name=N'Atomic fixture';
                WAITFOR DELAY '00:00:00.025';
                SET @n=@n+1;
            END;
        """)
    with ThreadPoolExecutor(max_workers=4) as pool:
        writer = pool.submit(update)
        replies = list(pool.map(lambda _: qa.request(snapshot_url, token), range(12)))
        writer.result()
    qa.check("EDGE17 Concurrent writes and report reads never mix values from two snapshots",
             all(status == 200 and data["income"] == data["expense"] in (10, 40)
                 and data["openingBalance"] == data["balance"] == 1440
                 and data["runningBalance"][0]["balance"] == 1440
                 and data["expensesByCategory"][0]["expense"] == data["expense"]
                 for status, data, _, _ in replies))


def main():
    env = qa.setup()
    env["Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command"] = "Information"
    qa.migrate(env)
    with qa.api(env) as (process, database_log):
        token, workspace, uid, _ = qa.account()
        ids = seed(workspace, uid, token)
        verify_auth_and_filters(env, token, workspace, uid, ids)
        qa.check("EDGE06 Leap day includes multiple same-day transactions and exact opening balance",
                 compare_periods(token, workspace, "2024-02-29", "2024-02-29", "day"))
        qa.check("EDGE07 Daily/weekly transition preserves empty and partial buckets",
                 compare_periods(token, workspace, "2024-02-12", "2024-03-13", "day")
                 and compare_periods(token, workspace, "2024-02-12", "2024-03-14", "week"))
        qa.check("EDGE08 Weekly/monthly transition uses calendar months and chronological year boundaries",
                 compare_periods(token, workspace, "2024-10-02", "2025-01-01", "week")
                 and compare_periods(token, workspace, "2024-10-01", "2025-01-03", "month"))
        day = qa.request(report(workspace, "2024-02-29", "2024-02-29"), token)[1]
        rounded = (Decimal(100) / 3).quantize(Decimal("0.01"), rounding=ROUND_HALF_UP)
        qa.check("EDGE09 Pie percentages and tie ordering match independently derived decimal amounts",
                 len(day["expensesByCategory"]) == 3 and
                 all(amount(group["percentage"]) == rounded for group in day["expensesByCategory"]) and
                 [group["categoryId"] for group in day["expensesByCategory"]] == sorted(ids[key] for key in ("Food", "Books", "Transport")))
        path = f"/api/workspaces/{workspace}/dashboard"
        monthly = qa.request(path + "/expenses-over-time", token)[1]
        by_category = qa.request(path + "/expenses-by-category?startDate=2024-02-29&endDate=2024-02-29", token)[1]
        qa.check("EDGE10 Legacy monthly and category endpoints agree with seeded ledger and optional date defaults",
                 [(row["year"], row["month"], amount(row["total"])) for row in monthly] ==
                 [(2024, 2, Decimal("0.03")), (2024, 3, Decimal("18.21")), (2024, 12, Decimal("1.03"))] and
                 len(by_category) == 3 and all(amount(row["total"]) == Decimal("0.01") for row in by_category)
                 and amount(qa.request(path + "/balance?endDate=2024-02-28", token)[1]) == Decimal("100.03"))
        verify_files(token, workspace, uid, ids)
        verify_csv_formula_guards()
        verify_pdf_fallback_and_overflow(token, workspace, uid)
        verify_large_and_concurrent(token, uid, process, database_log)


if __name__ == "__main__":
    main()
