"""Verify dashboard calculations, direct reports and workspace hub authorization."""

import csv
import io
import json
import subprocess
from decimal import Decimal

import run as qa


def money(value):
    return Decimal(str(value))


def join_workspace(token, workspace):
    connection = qa.listen_for_privacy_events(token)
    message = {"type": 1, "invocationId": "join", "target": "JoinWorkspaceGroup", "arguments": [workspace]}
    assert qa.request(connection, token, json.dumps(message).encode() + b"\x1e", method="POST", timeout=8)[0] == 200
    status, _, _, raw = qa.request(connection, token, timeout=8)
    assert status == 200
    frames = [json.loads(part) for part in raw.split(b"\x1e") if part]
    return next(frame for frame in frames if frame.get("invocationId") == "join")


def main():
    env = qa.setup()
    qa.migrate(env)
    with qa.api(env):
        user, workspace, uid, _ = qa.account()
        other, other_workspace, other_uid, _ = qa.account()
        empty_user, empty_workspace, _, _ = qa.account()
        admin, _ = qa.administrator()
        qa.financial_fixture(workspace, uid)
        qa.financial_fixture(other_workspace, other_uid)
        category = int(qa.sql(f"SELECT Id FROM Categories WHERE WorkspaceId={workspace}"))
        foreign = int(qa.sql(f"SELECT Id FROM Categories WHERE WorkspaceId={other_workspace}"))
        qa.sql(f"""
            UPDATE Categories SET Name=N'Hidden workspace category' WHERE Id={foreign};
            INSERT INTO Categories (Name,WorkspaceId,CreatedByUserId) VALUES (N'Transport',{workspace},'{uid}');
            DECLARE @transport int = SCOPE_IDENTITY();
            INSERT INTO Categories (Name,WorkspaceId,CreatedByUserId) VALUES (N'Unused category',{workspace},'{uid}');
            INSERT INTO Transactions (Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId) VALUES
                (N'Opening income',60.00,'2025-09-20',0,{category},{workspace},'{uid}'),
                (N'Opening expense',4.50,'2025-09-25',1,@transport,{workspace},'{uid}'),
                (N'Income first day',100.25,'2025-10-01',0,{category},{workspace},'{uid}'),
                (N'October expense',2.10,'2025-10-15',1,{category},{workspace},'{uid}'),
                (N'November income',30.12,'2025-11-01',0,{category},{workspace},'{uid}'),
                (N'Expense last day',7.02,'2025-11-30',1,@transport,{workspace},'{uid}'),
                (N'Outside range',9999.99,'2025-12-01',0,{category},{workspace},'{uid}'),
                (N'Historical zero',0,'2025-08-01',1,{category},{workspace},'{uid}');
            UPDATE Budgets SET MonthlyLimit=12.34 WHERE WorkspaceId={workspace};
            INSERT INTO Budgets (CategoryId,MonthlyLimit,Date,WorkspaceId,CreatedByUserId) VALUES
                ({category},2.00,'2025-10-01',{workspace},'{uid}'),
                (@transport,6.99,'2025-11-01',{workspace},'{uid}'),
                ({category},50,'2025-12-01',{workspace},'{uid}');
            UPDATE SavingGoals SET SavedAmount=25 WHERE WorkspaceId={workspace};
            INSERT INTO SavingGoals (Name,TargetAmount,SavedAmount,WorkspaceId,CreatedByUserId)
                VALUES (N'Completed',25,25,{workspace},'{uid}');
            DECLARE @completed int = SCOPE_IDENTITY();
            INSERT INTO SavingGoals (Name,TargetAmount,SavedAmount,WorkspaceId,CreatedByUserId)
                VALUES (N'Completed after range',30,30,{workspace},'{uid}');
            DECLARE @future int = SCOPE_IDENTITY();
            INSERT INTO SavingGoalContributions (SavingGoalId,CreatedByUserId,Amount,Date) VALUES
                (@completed,'{uid}',25,'2025-10-10'),(@future,'{uid}',10,'2025-09-01'),(@future,'{uid}',20,'2025-12-05');
        """)
        base = f"/api/workspaces/{workspace}/dashboard"
        dates = "?startDate=2025-10-01&endDate=2025-11-30"
        path = base + "/report" + dates
        status, chart, _, _ = qa.request(path, user)
        qa.check("Dashboard summary separates selected flows, opening and closing balances",
                 status == 200 and tuple(money(chart[key]) for key in ("income", "expense", "netChange", "openingBalance", "balance")) ==
                 (Decimal("130.37"), Decimal("21.46"), Decimal("108.91"), Decimal("55.50"), Decimal("164.41")))
        options = chart["categoryOptions"]
        qa.check("One report supplies the workspace category options, including categories with no activity",
                 {row["name"] for row in options} == {'Groceries عربي, \"a\"', "Transport", "Unused category"} and
                 category in {row["categoryId"] for row in options} and chart["transactionScope"] == chart["savingsScope"] == "workspace" and
                 chart["categoryId"] is None and chart["startDate"] == "2025-10-01" and chart["endDate"] == "2025-11-30")
        qa.check("Goal funding is counted once and future contributions are excluded",
                 money(chart["allocatedToSavingGoals"]) == Decimal("60") and
                 money(chart["availableToSpend"]) == money(chart["workspaceBalance"]) - Decimal("60") == Decimal("104.41"))
        bars = chart["incomeVsExpenses"]
        line = chart["runningBalance"]
        qa.check("Weekly bars include empty weeks and sum to period income and expenses",
                 chart["granularity"] == "week" and bars[0]["startDate"] == "2025-10-01" and
                 bars[0]["endDate"] == "2025-10-05" and bars[1]["income"] == bars[1]["expense"] == 0 and
                 sum(money(row["income"]) for row in bars) == money(chart["income"]) and
                 sum(money(row["expense"]) for row in bars) == money(chart["expense"]))
        qa.check("Line carries the previous closing balance through gaps and matches the summary",
                 len(line) == len(bars) and money(line[0]["balance"]) == money(line[1]["balance"]) == Decimal("155.75") and
                 line[-1]["date"] == "2025-11-30" and money(line[-1]["balance"]) == money(chart["balance"]))
        pie = chart["expensesByCategory"]
        qa.check("Pie contains expense amounts and independently rounded percentages by category",
                 [(row["name"], money(row["expense"]), money(row["percentage"])) for row in pie] ==
                 [('Groceries عربي, "a"', Decimal("14.44"), Decimal("67.29")), ("Transport", Decimal("7.02"), Decimal("32.71"))] and
                 sum(money(row["expense"]) for row in pie) == money(chart["expense"]))
        insights = chart["activityInsights"]
        qa.check("Insights report the top category, goal status, budgets at the limit and counts",
                 insights["topSpendingCategory"] == pie[0] and insights["completedSavingGoals"] == 1 and
                 insights["activeSavingGoals"] == 2 and insights["budgetsOnTrack"] == 1 and
                 insights["transactionCount"] == 5 and insights["categoryCount"] == 2)
        partial = qa.request(base + "/report?startDate=2025-10-16&endDate=2025-11-15", user)[1]
        qa.check("Partial-month budgets include earlier spending and exclude activity after the report end",
                 partial["activityInsights"]["budgetsOnTrack"] == 2)
        filtered = qa.request(path + f"&categoryId={category}", user)[1]
        qa.check("Category filters apply to the charts and activity without misallocating workspace savings",
                 money(filtered["openingBalance"]) == Decimal("60") and money(filtered["balance"]) == Decimal("175.93") and
                 money(filtered["expense"]) == Decimal("14.44") and len(filtered["expensesByCategory"]) == 1 and
                 filtered["expensesByCategory"][0]["percentage"] == 100 and
                 filtered["activityInsights"]["transactionCount"] == 4 and filtered["activityInsights"]["categoryCount"] == 1 and
                 filtered["activityInsights"]["budgetsOnTrack"] == 1 and filtered["availableToSpend"] == chart["availableToSpend"] and
                 filtered["workspaceBalance"] == chart["workspaceBalance"] and filtered["categoryOptions"] == options and
                 filtered["categoryId"] == category and filtered["transactionScope"] == "category" and filtered["savingsScope"] == "workspace")
        daily = qa.request(base + "/report?startDate=2025-11-14&endDate=2025-11-16", user)[1]
        long = qa.request(base + "/report?startDate=2025-09-01&endDate=2025-12-31", user)[1]
        qa.check("Short ranges group by day and long ranges by calendar month",
                 daily["granularity"] == "day" and [money(row["balance"]) for row in daily["runningBalance"]] ==
                 [Decimal("183.77"), Decimal("171.43"), Decimal("171.43")] and long["granularity"] == "month" and
                 [row["endDate"] for row in long["incomeVsExpenses"]] ==
                 ["2025-09-30", "2025-10-31", "2025-11-30", "2025-12-31"])
        empty = qa.request(f"/api/workspaces/{empty_workspace}/dashboard/report" +
                           "?startDate=9999-12-30&endDate=9999-12-31", empty_user)[1]
        zero = qa.request(base + "/report?startDate=2025-08-01&endDate=2025-08-01", user)[1]
        quiet = qa.request(base + "/report?startDate=2025-11-16&endDate=2025-11-17", user)[1]
        qa.check("Empty and zero-expense series stay defined, and quiet ranges carry the opening balance",
                 all(empty[key] == 0 for key in ("income", "expense", "balance", "availableToSpend")) and
                 len(empty["incomeVsExpenses"]) == 2 and empty["expensesByCategory"] == [] and
                 empty["activityInsights"]["topSpendingCategory"] is None and
                 zero["expense"] == zero["expensesByCategory"][0]["percentage"] == 0 and
                 zero["activityInsights"]["topSpendingCategory"] is None and
                 money(quiet["balance"]) == money(quiet["openingBalance"]) == Decimal("171.43"))
        qa.check("Dashboard validates filters and checks membership for every report format",
                 all(qa.request(base + "/report" + query, user)[0] == 400 for query in (
                     "", "?startDate=bad&endDate=2025-11-30", "?startDate=2000-01-01&endDate=2025-11-30",
                     "?startDate=2025-11-30&endDate=2025-11-01", dates + "&categoryId=0",
                     dates + f"&categoryId={foreign}", dates + "&format=xlsx")) and
                 all(qa.request(path + f"&format={fmt}", other)[0] == 403 and
                     qa.request(path + f"&format={fmt}")[0] == 401 for fmt in ("json", "csv", "pdf")))
        qa.check("Existing totals still report income, expense and net change for the period",
                 all(money(qa.request(base + "/" + name + dates, user)[1]) == money(chart[key])
                     for name, key in (("income", "income"), ("expense", "expense"), ("balance", "netChange"))))
        status, legacy_savings, _, _ = qa.request(base + "/saving-goals-summary", user)
        qa.check("The original savings route returns all-time balances and current goal funding",
                 status == 200 and tuple(money(legacy_savings[key]) for key in ("totalBalance", "allocatedToGoals", "availableBalance")) ==
                 (Decimal("10164.40"), Decimal("80"), Decimal("10084.40")) and
                 qa.request(base + "/saving-goals-summary", other)[0] == 403)
        status, legacy_insights, _, _ = qa.request(base + "/activity-insights" + dates, user)
        qa.check("The original insights route keeps its response shape and current goal and category counts",
                 status == 200 and legacy_insights["recordedActivity"] == 5 and legacy_insights["totalCategories"] == 3 and
                 legacy_insights["completedGoals"] == 2 and legacy_insights["totalGoals"] == 3 and
                 legacy_insights["topSpendingCategory"] == pie[0]["name"] and money(legacy_insights["topSpendingAmount"]) == Decimal("14.44") and
                 legacy_insights["budgetsOnTrack"] == 1 and legacy_insights["totalBudgets"] == 3 and
                 qa.request(base + "/activity-insights" + dates, other)[0] == 403)

        status, _, headers, raw = qa.request(path + "&format=csv", user)
        rows = list(csv.DictReader(io.StringIO(raw.decode())))
        summary = {row["label"]: row for row in rows if row["section"] == "summary"}
        csv_bars = [row for row in rows if row["section"] == "period"]
        categories = [row for row in rows if row["section"] == "expense_category"]
        qa.check("Direct CSV contains the selected dates, summary, running balance, category names and insights",
                 status == 200 and headers["Content-Type"].startswith("text/csv") and
                 summary["report"]["start_date"] == "2025-10-01" and summary["report"]["end_date"] == "2025-11-30" and
                 money(summary["available_to_spend"]["amount"]) == Decimal("104.41") and
                 money(csv_bars[-1]["balance"]) == Decimal("164.41") and
                 categories[0]["label"] == pie[0]["name"] and money(categories[0]["percentage"]) == Decimal("67.29") and
                 any(row["label"] == "transaction_count" and row["amount"] == "5" for row in rows))
        status, _, headers, raw = qa.request(path + f"&categoryId={category}&format=pdf", user)
        text = subprocess.run(["pdftotext", "-", "-"], input=raw, capture_output=True, check=True).stdout.decode()
        qa.check("Direct PDF contains the filtered dates and category, figures, insights and expense percentages",
                 status == 200 and headers["Content-Type"] == "application/pdf" and all(value in text for value in (
                     "2025-10-01 to 2025-11-30", f"Category ID: {category}", "Income: 130.37", "Expenses: 14.44",
                     "Balance: 175.93", "Allocated to saving goals: 60", "Available to spend: 104.41", "Transactions: 4",
                     "Expense distribution by category", "100%")) and "Transport" not in text)
        qa.check("Dashboard downloads do not create or consume admin requests",
                 qa.request(path + "&format=csv", user)[0] == 200 and
                 qa.submit(user, "csv", "analytics", workspaceId=workspace,startDate="2025-10-01",endDate="2025-11-30")[0] == 400 and
                 qa.count("ExportRequests", "1=1") == 0)
        status, organization, _, _ = qa.request("/api/workspaces", other, {"name": "QA analytics organization"})
        assert status == 201
        qa.sql(f"INSERT INTO WorkspaceMembers (WorkspaceId,UserId,Role,JoinedAt) VALUES ({organization['id']},'{uid}',1,SYSUTCDATETIME())")
        qa.check("Organization members can download analytics and the admin role alone grants no access",
                 qa.request(f"/api/workspaces/{organization['id']}/dashboard/report" + dates + "&format=pdf", user)[0] == 200 and
                 qa.request(path + "&format=pdf", admin)[0] == 403)
        qa.check("Workspace hub accepts members and rejects nonmembers",
                 "error" not in join_workspace(user, workspace) and "member" in join_workspace(other, workspace)["error"])
        qa.sql(f"UPDATE Transactions SET CategoryId={foreign} WHERE WorkspaceId={workspace} AND Name=N'October expense'")
        replies = [qa.request(base + route + dates, user) for route in ("/report", "/expenses-by-category", "/activity-insights")]
        qa.check("Dashboard category responses protect foreign category names",
                 all(reply[0] == 409 and b"Hidden workspace category" not in reply[3] for reply in replies))


if __name__ == "__main__":
    main()
