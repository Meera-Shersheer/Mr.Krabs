"""Verify Dashboard refetch after all team SignalR events on disposable SQL Server."""

import json
from urllib.parse import urlencode

import run as qa


class WorkspaceEvents:
    def __init__(self, token, workspace, hub="/hubs/financial-tracker"):
        self.token = token
        status, body, _, _ = qa.request(hub + "/negotiate?negotiateVersion=1", token, method="POST")
        assert status == 200
        self.path = hub + "?" + urlencode({"id": body["connectionToken"]})
        assert qa.request(self.path, self.token, timeout=12)[0] == 200
        self.send({"protocol": "json", "version": 1})
        assert self.poll() == [{}]
        self.sequence = 0
        self.workspace = workspace
        _, reply = self.join(workspace)
        assert "error" not in reply

    def send(self, message):
        assert qa.request(self.path, self.token, json.dumps(message).encode() + b"\x1e",
                          method="POST", timeout=12)[0] == 200

    def poll(self):
        status, _, _, raw = qa.request(self.path, self.token, timeout=12)
        assert status == 200
        return [json.loads(part) for part in raw.split(b"\x1e") if part]

    def join(self, workspace):
        # The completion acts as a marker after events already sent to this connection.
        self.sequence += 1
        invocation = str(self.sequence)
        self.send({"type": 1, "invocationId": invocation, "target": "JoinWorkspaceGroup", "arguments": [workspace]})
        observed = []
        while True:
            frames = self.poll()
            observed.extend(frame["target"] for frame in frames if "target" in frame)
            reply = next((frame for frame in frames if frame.get("invocationId") == invocation), None)
            if reply is not None:
                return observed, reply

    def drain(self):
        events, reply = self.join(self.workspace)
        assert "error" not in reply
        return events


def main():
    env = qa.setup()
    qa.migrate(env)
    with qa.api(env):
        token, workspace, uid, _ = qa.account()
        other, other_workspace, other_id, _ = qa.account()
        own_events = WorkspaceEvents(token, workspace, "/api/privacy/events")
        other_events = WorkspaceEvents(other, other_workspace)
        qa.check("LIVE01 Nonmembers cannot join the workspace or receive its events",
                 "error" in other_events.join(workspace)[1])
        qa.sql(f"""
            INSERT INTO WorkspaceMembers(WorkspaceId,UserId,Role,JoinedAt)
            VALUES({workspace},'{other_id}',1,SYSUTCDATETIME())
        """)

        root = f"/api/workspaces/{workspace}/"
        report_path = root + "dashboard/report?startDate=2025-11-01&endDate=2025-11-30"
        selected = None
        qa.sql(f"""
            INSERT INTO Categories(Name,WorkspaceId,CreatedByUserId) VALUES(N'Other income category',{workspace},'{uid}');
            DECLARE @category int=SCOPE_IDENTITY();
            INSERT INTO Transactions(Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId)
            VALUES(N'Unfiltered income',100,'2025-11-15',0,@category,{workspace},'{uid}');
        """)

        def metric(chart, field):
            return chart["activityInsights"][field]

        def get(path):
            status, body, _, _ = qa.request(root + path, token)
            assert status == 200, (path, status)
            return body

        def change(number, event, path, verb, expected_status, refetch, body=None, filter_status=200):
            status, payload, _, _ = qa.request(root + path, token, body, method=verb)
            assert status == expected_status, (event, status)
            local = own_events.drain()
            unrelated = other_events.drain()
            query = report_path + (f"&categoryId={selected}" if selected is not None else "")
            report_status, chart, _, _ = qa.request(query, token)
            qa.check("LIVE" + str(number).zfill(2) + f" {event} stays workspace-scoped while notification updates reach recipients outside that group",
                     local.count(event) == 1 and event not in unrelated
                     and "NotificationsUpdated" in unrelated
                     and report_status == filter_status and refetch(chart))
            return payload

        category = change(2, "CategoryCreated", "categories", "POST", 201,
                          lambda c: any(row["name"] == "Event market" for row in c["categoryOptions"]),
                          {"name": "Event market"})
        selected = category["id"]
        cat_path = f"categories/{selected}"
        expense = {"name": "Event expense", "categoryName": "Event market", "amount": 8,
                   "date": "2025-11-15", "type": "Expense", "timeZoneId": "UTC"}
        tx = change(3, "TransactionCreated", "transactions", "POST", 201,
                    lambda c: c["categoryId"] == selected and c["expense"] == 8 and c["balance"] == -8
                    and c["income"] == 0 and c["workspaceBalance"] == 92, expense)
        tx_path = f"transactions/{tx['id']}"
        change(4, "CategoryUpdated", cat_path, "PUT", 204,
               lambda c: c["expensesByCategory"][0]["name"] == "Renamed market" and c["expense"] == 8,
               {"name": "Renamed market", "rowVersion": get(cat_path)["rowVersion"]})
        update = dict(expense, categoryName="Renamed market", amount=6, rowVersion=get(tx_path)["rowVersion"])
        change(5, "TransactionUpdated", tx_path, "PUT", 204,
               lambda c: c["expense"] == 6 and c["runningBalance"][-1]["balance"] == -6, update)

        failed = qa.request(root + tx_path, token, dict(update, amount=99), method="PUT")
        after = qa.request(report_path + f"&categoryId={selected}", token)[1]
        qa.check("LIVE06 Stale write does not broadcast or change the selected Dashboard",
                 failed[0] == 409 and "TransactionUpdated" not in own_events.drain() and after["expense"] == 6)

        budget_input = {"categoryName": "Renamed market", "monthlyLimit": 7, "date": "2025-11-01"}
        budget = change(7, "BudgetCreated", "budgets", "POST", 201,
                        lambda c: metric(c, "budgetsOnTrack") == 1, budget_input)
        budget_path = f"budgets/{budget['id']}"
        budget_state = get(budget_path)
        assert budget_state["amountSpent"] == 6 and budget_state["remainingAmount"] == 1
        change(8, "BudgetUpdated", budget_path, "PUT", 204,
               lambda c: metric(c, "budgetsOnTrack") == 0,
               dict(budget_input, monthlyLimit=5, rowVersion=budget_state["rowVersion"]))
        assert get(budget_path)["remainingAmount"] == -1

        def delete(path):
            return path + "?" + urlencode({"rowVersion": get(path)["rowVersion"]})

        change(9, "BudgetDeleted", delete(budget_path), "DELETE", 204,
               lambda c: metric(c, "budgetsOnTrack") == 0 and c["expense"] == 6)
        goal = change(10, "SavingGoalCreated", "saving-goals", "POST", 201,
                      lambda c: metric(c, "activeSavingGoals") == 1, {"name": "Event goal", "targetAmount": 3})
        goal_path = f"saving-goals/{goal['id']}"
        change(11, "SavingGoalUpdated", goal_path, "PUT", 204,
               lambda c: metric(c, "activeSavingGoals") == 1 and get(goal_path)["targetAmount"] == 4,
               {"name": "Event goal", "targetAmount": 4, "rowVersion": get(goal_path)["rowVersion"]})
        contribution = change(12, "SavingGoalContributionAdded", goal_path + "/contributions", "POST", 201,
                              lambda c: c["expense"] == 6 and c["balance"] == -6
                              and c["availableToSpend"] == 90 and metric(c, "completedSavingGoals") == 1,
                              {"amount": 4, "date": "2025-11-20", "timeZoneId": "UTC"})
        change(13, "SavingGoalContributionDeleted", goal_path + f"/contributions/{contribution['id']}", "DELETE", 204,
               lambda c: c["allocatedToSavingGoals"] == 0 and c["availableToSpend"] == 94
               and metric(c, "completedSavingGoals") == 0 and metric(c, "activeSavingGoals") == 1)
        change(14, "SavingGoalDeleted", delete(goal_path), "DELETE", 204,
               lambda c: metric(c, "activeSavingGoals") == 0)
        change(15, "TransactionDeleted", delete(tx_path), "DELETE", 204,
               lambda c: c["expense"] == 0 and c["balance"] == 0 and c["workspaceBalance"] == 100)
        change(16, "CategoryDeleted", delete(cat_path), "DELETE", 204,
               lambda c: b"does not belong" in c, filter_status=400)
        qa.check("LIVE17 The deleted category disappears from the unfiltered filter options",
                 all(item["categoryId"] != selected for item in qa.request(report_path, token)[1]["categoryOptions"]))

        status, organization, _, _ = qa.request("/api/workspaces", token, {"name": "Live membership changes"})
        assert status == 201
        org = organization["id"]
        qa.sql(f"INSERT INTO WorkspaceMembers(WorkspaceId,UserId,Role,JoinedAt) VALUES({org},'{other_id}',1,SYSUTCDATETIME())")
        assert "error" not in other_events.join(org)[1]
        members = qa.request(f"/api/workspaces/{org}/members", token)[1]
        version = next(member["rowVersion"] for member in members if member["userId"] == other_id)
        status = qa.request(f"/api/workspaces/{org}/members/{other_id}?" + urlencode({"rowVersion": version}),
                            token, method="DELETE")[0]
        assert status == 204, status
        org_report = f"/api/workspaces/{org}/dashboard/report?startDate=2025-11-01&endDate=2025-11-30"
        qa.check("LIVE18 A removed member loses Dashboard access and cannot join the group again",
                 qa.request(org_report, other)[0] == 403 and "error" in other_events.join(org)[1])
        assert qa.request(f"/api/workspaces/{org}/categories", token, {"name": "After removal"})[0] == 201
        qa.check("LIVE19 A previously subscribed removed member receives no further workspace events",
                 "CategoryCreated" not in other_events.drain())


if __name__ == "__main__":
    main()
