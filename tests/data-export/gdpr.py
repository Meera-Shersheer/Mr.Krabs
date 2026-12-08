"""Check personal reports and permanent account deletion on disposable SQL Server."""

import json

import run as qa


DELETION_REQUESTS = "/api/privacy/account/deletion-requests"


def approved_deletion(token, admin):
    status, row, _, _ = qa.request(DELETION_REQUESTS, token, method="POST")
    assert status == 201, status
    assert qa.decide(admin, row["id"])[0] == 200
    return row["id"]


def delete_account(token, password, request_id=None, confirm=True):
    path = "/api/privacy/account" + (f"?requestId={request_id}" if request_id else "")
    return qa.request(path, token, {"confirm": confirm, "password": password}, method="DELETE")


def main():
    env = qa.setup()
    qa.migrate(env, "MakeGdprAttributionOptional")
    with qa.api(env):
        user, workspace, uid, credentials = qa.account()
        other, other_workspace, other_uid, other_credentials = qa.account()
        admin, _ = qa.administrator()
        qa.financial_fixture(workspace, uid)
        qa.financial_fixture(other_workspace, other_uid)
        status, organization, _, _ = qa.request("/api/workspaces", other, {"name": "QA shared organization"})
        assert status == 201
        organization_id = organization["id"]
        qa.financial_fixture(organization_id, other_uid)
        qa.sql(f"""
            INSERT INTO WorkspaceMembers (WorkspaceId,UserId,Role,JoinedAt)
                VALUES ({organization_id},'{uid}',1,SYSUTCDATETIME());
            DECLARE @sharedCategory int = (SELECT Id FROM Categories WHERE WorkspaceId={organization_id});
            DECLARE @hiddenCategory int = (SELECT Id FROM Categories WHERE WorkspaceId={other_workspace});
            INSERT INTO Transactions (Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId)
                VALUES (N'My shared expense',18.05,'2025-11-01',1,@sharedCategory,{organization_id},'{uid}'),
                       (N'My row with a hidden category',4.75,'2025-11-02',1,@hiddenCategory,{workspace},'{uid}');
            UPDATE Budgets SET CategoryId=@hiddenCategory WHERE WorkspaceId={workspace};
            UPDATE Transactions SET Name=N'Other users private financial marker' WHERE CreatedByUserId='{other_uid}';
            INSERT INTO WorkspaceInvitations (WorkspaceId,InviterUserId,InviteeEmail,Status,CreatedAt)
                VALUES ({organization_id},'{other_uid}','{credentials['email']}',0,SYSUTCDATETIME()),
                       ({organization_id},'{uid}','{other_credentials['email']}',0,SYSUTCDATETIME());
            INSERT INTO Notifications (RecipientUserId,ActorUserId,Msg,CreatedAt,IsRead)
                VALUES ('{uid}','{other_uid}',N'Visible received message',SYSUTCDATETIME(),1),
                       ('{other_uid}','{uid}',N'Private message for the other recipient',SYSUTCDATETIME(),0);
        """)
        own_request = qa.submit(user)[1]["id"]
        other_request = qa.submit(other, purpose="personal")[1]["id"]
        rid = qa.submit(user, purpose="personal")[1]["id"]
        assert qa.decide(admin, rid)[0] == 200
        path = "/api/privacy/personal-data"
        qa.check("Personal report rejects anonymous and invalid bearer tokens",
                 qa.download(None, rid, route=path)[0] == 401 and
                 qa.download("invalid-token", rid, route=path)[0] == 401)
        status, report, headers, raw = qa.download(user, rid, route=path)
        qa.check("Personal report returns own profile and approved JSON download",
                 status == 200 and headers["Content-Type"].startswith("application/json") and
                 "my-personal-data.json" in headers["Content-Disposition"] and
                 report["account"]["Email"] == credentials["email"] and report["account"]["Id"] == uid)
        qa.check("Personal report excludes credentials and other users' private data",
                 all(secret not in raw for secret in (b"PasswordHash", b"SecurityStamp", b"RefreshToken",
                     credentials["password"].encode(), other_credentials["email"].encode(),
                     b"Other users private financial marker", b"Private message for the other recipient")))
        qa.check("Personal report includes membership and invitation direction without contact fields",
                 {row["WorkspaceId"] for row in report["memberships"]} == {workspace, organization_id} and
                 {row["SentByYou"] for row in report["invitations"]} == {True, False} and
                 all("InviteeEmail" not in row and "InviterUserId" not in row for row in report["invitations"]))
        qa.check("Personal report only includes the outgoing notice metadata",
                 any(row["Message"] == "Visible received message" and row["Read"] for row in report["notifications"]) and
                 any(row["SentByYou"] and not row["Received"] and row["Message"] is None for row in report["notifications"]))
        finance = report["financialRecords"]
        transactions = {row["Name"]: row for row in finance["transactions"]}
        qa.check("Personal report includes all five types of own financial data and hides foreign category links",
                 all(finance[key] for key in ("categories", "transactions", "budgets", "savingGoals", "contributions")) and
                 transactions["My shared expense"]["CategoryId"] is not None and
                 transactions["My row with a hidden category"]["CategoryId"] is None and
                 finance["budgets"][0]["CategoryId"] is None)
        qa.check("Personal report includes only the requester's report history",
                 {row["Id"] for row in report["exportRequests"]} == {own_request, rid} and other_request.encode() not in raw)

        qa.check("Deletion request submission requires a valid account",
                 qa.request(DELETION_REQUESTS, method="POST")[0] == 401 and
                 qa.request(DELETION_REQUESTS, "invalid-token", method="POST")[0] == 401)
        admin_connection = qa.listen_for_privacy_events(admin)
        user_connection = qa.listen_for_privacy_events(user)
        replies = qa.race(lambda: qa.request(DELETION_REQUESTS, user, method="POST"),
                          lambda: qa.request(DELETION_REQUESTS, user, method="POST"))
        assert sorted(reply[0] for reply in replies) == [201, 409]
        deletion_id = next(reply[1]["id"] for reply in replies if reply[0] == 201)
        queue_row = next(row for row in qa.request(qa.QUEUE + "?status=pending", admin)[1] if row["id"] == deletion_id)
        qa.check("One deletion request is saved with a private notice and the admin queue refreshes",
                 queue_row["purpose"] == "deletion" and queue_row["format"] == "none" and queue_row["requesterId"] == uid and
                 qa.count("Notifications", f"RecipientUserId='{uid}' AND ActorUserId='{uid}' AND Msg LIKE '%account deletion request%'") == 1 and
                 qa.request(qa.QUEUE, user)[0] == 403 and qa.event_at(admin_connection, admin, "ComplianceQueueChanged") and
                 qa.event_at(user_connection, user, "NotificationsUpdated"))
        password = credentials["password"]
        qa.check("Deletion without approval or with a pending request is blocked even with the correct password",
                 delete_account(user, password)[0] == 403 and delete_account(user, password, deletion_id)[0] == 403 and
                 qa.decide(user, deletion_id)[0] == 403 and qa.count("AspNetUsers", f"Id='{uid}'") == 1)
        qa.check("A rejected deletion request cannot delete the account",
                 qa.decide(admin, deletion_id, "reject")[0] == 200 and delete_account(user, password, deletion_id)[0] == 403)
        deletion_id = approved_deletion(user, admin)
        qa.check("Approval leaves the account intact and is limited to the requesting user and purpose",
                 qa.count("AspNetUsers", f"Id='{uid}'") == 1 and qa.count("Transactions", f"CreatedByUserId='{uid}'") == 3 and
                 delete_account(other, other_credentials["password"], deletion_id)[0] == 403 and
                 qa.decide(admin, own_request)[0] == 200 and delete_account(user, password, own_request)[0] == 403 and
                 qa.download(user, deletion_id)[0] == qa.download(user, deletion_id, route=path)[0] == 404)
        qa.check("A revoked deletion approval cannot be used",
                 qa.decide(admin, deletion_id, "revoke")[0] == 200 and delete_account(user, password, deletion_id)[0] == 403)
        expired_id = approved_deletion(user, admin)
        qa.sql(f"UPDATE ExportRequests SET ExpiresAt=DATEADD(second,-1,SYSUTCDATETIME()) WHERE Id='{expired_id}'")
        qa.check("An expired approval leaves the account unchanged",
                 delete_account(user, password, expired_id)[0] == 403 and qa.count("AspNetUsers", f"Id='{uid}'") == 1)
        status, row, _, _ = qa.request(DELETION_REQUESTS, admin, method="POST")
        qa.check("An administrator cannot approve their own deletion request",
                 status == 201 and qa.decide(admin, row["id"])[0] == 403)

        verify_password_required(admin)
        verify_shared_deletion(admin, other, other_uid, user, uid)
        verify_delete_rollback(admin, other_uid)
        verify_cross_workspace_dependencies(admin, other_workspace, other_uid)
        verify_attribution_schema()


def verify_password_required(admin):
    user, workspace, uid, credentials = qa.account()
    approval = approved_deletion(user, admin)
    qa.check("Deletion still requires explicit confirmation and a valid current password",
             delete_account(user, credentials["password"], approval, confirm=False)[0] == 400 and
             delete_account(user, "", approval)[0] == 400 and
             delete_account(user, "incorrect", approval)[0] == 401)

    # Keep the disposable signed-in account, but remove its local password to exercise the guard.
    qa.sql(f"UPDATE AspNetUsers SET PasswordHash=NULL WHERE Id='{uid}'")
    response = qa.request(f"/api/privacy/account?requestId={approval}", user,
                          {"confirm": True}, method="DELETE")
    qa.check("Passwordless accounts must set a password through the auth module",
             response[0] == 409 and b"authentication module" in response[3] and
             qa.count("AspNetUsers", f"Id='{uid}' AND PasswordHash IS NULL") == 1 and
             qa.count("Workspaces", f"Id={workspace}") == 1 and
             qa.count("ExportRequests", f"Id='{approval}' AND Status='approved'") == 1)


def verify_shared_deletion(admin, successor, successor_id, ordinary_member, ordinary_member_id):
    owner, personal_id, owner_id, credentials = qa.account()
    password = credentials["password"]
    qa.sql(f"""UPDATE AspNetUsers SET FullName=N'QA Former Owner' WHERE Id='{owner_id}';
        UPDATE AspNetUsers SET FullName=N'QA Active Member' WHERE Id='{ordinary_member_id}';""")
    status, organization, _, _ = qa.request("/api/workspaces", owner, {"name": "QA transfer and deletion"})
    assert status == 201
    organization_id = organization["id"]
    path = f"/api/workspaces/{organization_id}"
    qa.financial_fixture(personal_id, owner_id)
    qa.financial_fixture(organization_id, owner_id)
    approval = approved_deletion(owner, admin)
    blocked = delete_account(owner, password, approval)
    qa.check("Owner with no eligible successor is told why deletion is blocked",
             blocked[0] == 409 and b"no eligible successor" in blocked[3] and
             qa.count("ExportRequests", f"Id='{approval}' AND Status='approved'") == 1)

    qa.sql(f"""
        INSERT INTO WorkspaceMembers (WorkspaceId,UserId,Role,JoinedAt)
            VALUES ({organization_id},'{successor_id}',1,SYSUTCDATETIME()),
                   ({organization_id},'{ordinary_member_id}',1,SYSUTCDATETIME());
        INSERT INTO Notifications (RecipientUserId,ActorUserId,Msg,CreatedAt,IsRead)
            VALUES ('{successor_id}','{owner_id}',N'QA Former Owner legacy private text',SYSUTCDATETIME(),1),
                   ('{successor_id}','{ordinary_member_id}',N'Unrelated shared notice',SYSUTCDATETIME(),1),
                   ('{successor_id}',NULL,N'QA system notification',SYSUTCDATETIME(),0);
        INSERT INTO SavingGoalContributions (SavingGoalId, CreatedByUserId, Amount, Date)
            SELECT Id, '{ordinary_member_id}', 7.25, '2025-11-16'
            FROM SavingGoals WHERE WorkspaceId={organization_id};
        UPDATE SavingGoals SET SavedAmount=27.25 WHERE WorkspaceId={organization_id};
        INSERT INTO AspNetUserLogins (LoginProvider,ProviderKey,ProviderDisplayName,UserId)
            VALUES ('fixture','external-id','Fixture','{owner_id}');
        INSERT INTO AspNetUserTokens (UserId,LoginProvider,Name,Value)
            VALUES ('{owner_id}','fixture','saved-token','fixture-value');
        INSERT INTO AspNetUserClaims (UserId,ClaimType,ClaimValue)
            VALUES ('{owner_id}','fixture','fixture-value');
        INSERT INTO AspNetRoles (Id,Name,NormalizedName)
            VALUES ('qa-gdpr-role','QA GDPR Role','QA GDPR ROLE');
        INSERT INTO AspNetUserRoles (UserId,RoleId) VALUES ('{owner_id}','qa-gdpr-role');
    """)
    members = {row["userId"]: row for row in qa.request(path + "/members", owner)[1]}
    transfer = {"currentOwnerRowVersion": members[owner_id]["rowVersion"],
                "newOwnerRowVersion": members[successor_id]["rowVersion"]}
    endpoint = path + f"/members/{successor_id}/owner"
    qa.check("Deletion stays blocked while there is an eligible successor and the user remains owner",
             delete_account(owner, password, approval)[0] == 409 and
             qa.count("WorkspaceMembers", f"WorkspaceId={organization_id} AND UserId='{owner_id}' AND Role=0") == 1)
    qa.check("The existing transfer still rejects a non-owner and stale membership versions",
             qa.request(endpoint, ordinary_member, transfer)[0] == 403 and
             qa.request(endpoint, owner, dict(transfer, currentOwnerRowVersion="AAAAAAAAAAA="))[0] == 409)
    qa.check("The existing transfer succeeds and stores a notification for the successor",
             qa.request(endpoint, owner, transfer)[0] == 204 and
             qa.count("Notifications", f"RecipientUserId='{successor_id}' AND ActorUserId='{owner_id}' "
                      "AND Msg LIKE N'QA Former Owner transferred%'") == 1)

    # Compare retained values separately from authorship and automatically generated row versions.
    def financial_values():
        return qa.sql(f"""
            SELECT c.Id,c.Name,t.Id,t.Name,t.Amount,t.Date,t.Type,t.CategoryId,
                   b.Id,b.MonthlyLimit,b.Date,b.CategoryId,
                   g.Id,g.Name,g.SavedAmount,g.TargetAmount,s.Id,s.SavingGoalId,s.Amount,s.Date
            FROM Categories c
            JOIN Transactions t ON t.CategoryId=c.Id AND t.WorkspaceId=c.WorkspaceId
            JOIN Budgets b ON b.CategoryId=c.Id AND b.WorkspaceId=c.WorkspaceId
            JOIN SavingGoals g ON g.WorkspaceId=c.WorkspaceId
            JOIN SavingGoalContributions s ON s.SavingGoalId=g.Id
            WHERE c.WorkspaceId={organization_id} ORDER BY s.Id;
        """)

    before = financial_values()
    dashboard = path + "/dashboard/report?startDate=2025-11-01&endDate=2025-11-30"
    dashboard_before = qa.request(dashboard, successor)
    budgets_before = qa.request(path + "/budgets", successor)
    goals_response = qa.request(path + "/saving-goals", successor)
    assert goals_response[0] == 200
    goal_id = goals_response[1][0]["id"]
    contribution_path = path + f"/saving-goals/{goal_id}/contributions"
    status, before_contributions, _, _ = qa.request(contribution_path, successor)
    assert status == 200
    before_contribution = next(row for row in before_contributions if row["createdByUserId"] == owner_id)
    before_active_contribution = next(row for row in before_contributions if row["createdByUserId"] == ordinary_member_id)
    before_notices = qa.request("/api/notifications", successor)[1]
    before_notice = next(row for row in before_notices if row["msg"].startswith("QA Former Owner transferred"))
    qa.check("The active creator and actor display their actual names before deletion",
             before_contribution["createdByUserName"] == "QA Former Owner" and
             before_contribution["createdByUserId"] == owner_id and
             before_notice["actorUserFullName"] == "QA Former Owner" and
             before_notice["actorUserId"] == owner_id)

    replies = qa.race(lambda: delete_account(owner, password, approval),
                      lambda: delete_account(owner, password, approval))
    statuses = sorted(reply[0] for reply in replies)
    qa.check("Only one concurrent approved deletion succeeds and the old login is rejected",
             statuses[0] == 200 and statuses[1] in {401, 403, 409} and
             qa.request("/api/auth/login", data=credentials)[0] == 401 and
             qa.request("/api/privacy/export-requests", token=owner)[0] == 401)
    qa.check("Personal workspace, inbox, approvals and Identity dependencies are removed",
             qa.count("Workspaces", f"Id={personal_id}") == 0 and
             qa.count("AspNetUsers", f"Id='{owner_id}'") == 0 and
             all(qa.count(table, f"WorkspaceId={personal_id}") == 0 for table in
                 ("Categories", "Transactions", "Budgets", "SavingGoals")) and
             qa.count("SavingGoalContributions", f"CreatedByUserId='{owner_id}'") == 0 and
             qa.count("Notifications", f"RecipientUserId='{owner_id}'") == 0 and
             all(qa.count(table, f"UserId='{owner_id}'") == 0 for table in
                 ("AspNetUserLogins", "AspNetUserTokens", "AspNetUserClaims", "AspNetUserRoles",
                  "ExportRequests", "WorkspaceMembers")))
    qa.check("All five shared financial records survive with identical values and null attribution",
             before and before == financial_values() and
             all(qa.count(table, f"WorkspaceId={organization_id} AND CreatedByUserId IS NULL") == 1
                 for table in ("Categories", "Transactions", "Budgets", "SavingGoals")) and
             qa.count("SavingGoalContributions", "CreatedByUserId IS NULL AND SavingGoalId IN "
                      f"(SELECT Id FROM SavingGoals WHERE WorkspaceId={organization_id})") == 1 and
             qa.count("WorkspaceMembers", f"WorkspaceId={organization_id} AND UserId='{successor_id}' AND Role=0") == 1)

    dashboard_after = qa.request(dashboard, successor)
    budgets_after = qa.request(path + "/budgets", successor)
    qa.check("Dashboard and budget reports retain the same financial results after attribution clears",
             dashboard_before[0] == dashboard_after[0] == budgets_before[0] == budgets_after[0] == 200 and
             dashboard_before[3] == dashboard_after[3] and
             [{key: value for key, value in row.items() if key != "rowVersion"} for row in budgets_before[1]] ==
             [{key: value for key, value in row.items() if key != "rowVersion"} for row in budgets_after[1]])
    notices = qa.request("/api/notifications", successor)[1]
    transfer_notice = next(row for row in notices if row["msg"] == "Organization ownership was transferred.")
    fallback = next(row for row in notices if row["msg"] == "A former member performed a workspace action.")
    status, same_notice, _, _ = qa.request(f"/api/notifications/{transfer_notice['id']}", successor)
    qa.check("Shared notifications retain their meaning and read state without the former actor",
             status == 200 and transfer_notice == same_notice and
             all(row["actorUserId"] is None and row["actorUserFullName"] == "Deleted User"
                 for row in (transfer_notice, fallback)) and fallback["isRead"] and
             all("QA Former Owner" not in row["msg"] for row in notices) and
             any(row["msg"] == "Unrelated shared notice" and row["actorUserId"] == ordinary_member_id for row in notices) and
             qa.request(f"/api/notifications/{transfer_notice['id']}", ordinary_member)[0] == 403)

    goal = qa.request(path + "/saving-goals", successor)[1][0]
    contributions = qa.request(contribution_path, successor)[1]
    after_contribution = next(row for row in contributions if row["id"] == before_contribution["id"])
    after_active_contribution = next(row for row in contributions if row["id"] == before_active_contribution["id"])
    active_notice = next(row for row in notices if row["msg"] == "Unrelated shared notice")
    system_notice = next(row for row in notices if row["msg"] == "QA system notification")
    system_status, same_system_notice, _, _ = qa.request(f"/api/notifications/{system_notice['id']}", successor)
    qa.check("Actorless system notice keeps its existing generic attribution",
             system_status == 200 and same_system_notice == system_notice and
             system_notice["actorUserId"] is None and system_notice["actorUserFullName"] == "Anonymous User")
    qa.check("Another member's contribution and notification keep their real display name",
             active_notice["actorUserId"] == ordinary_member_id and
             active_notice["actorUserFullName"] == "QA Active Member" and
             before_active_contribution == after_active_contribution and
             after_active_contribution["createdByUserName"] == "QA Active Member")
    qa.check("Contribution ID, goal, amount and date survive and repeat reads are consistent",
             all(before_contribution[key] == after_contribution[key] for key in ("id", "savingGoalId", "amount", "date")) and
             qa.request(contribution_path, successor)[1] == contributions and
             qa.request("/api/notifications", successor)[1] == notices)
    qa.check("Anonymous visitors cannot read contribution or notification attribution",
             qa.request(contribution_path)[0] == 401 and qa.request("/api/notifications")[0] == 401 and
             qa.request(f"/api/notifications/{system_notice['id']}")[0] == 401)
    qa.check("Deleted actor identity and email are absent from retained attribution and notice text",
             all(value.encode() not in json.dumps([after_contribution, transfer_notice, fallback]).encode()
                 for value in (owner_id, credentials["email"], "QA Former Owner")))

    evidence = {
        "before": {"contribution": before_contribution,
                   "notification": {key: before_notice[key] for key in ("id", "actorUserId", "actorUserFullName")}},
        "after": {"contribution": after_contribution,
                  "notification": {key: transfer_notice[key] for key in ("id", "actorUserId", "actorUserFullName", "msg")},
                  "systemNotification": {key: system_notice[key] for key in ("id", "actorUserId", "actorUserFullName", "msg")}},
        "sql": qa.sql(f"""
            SELECT CONCAT('category|',Id,'|',WorkspaceId,'|',COALESCE(CreatedByUserId,'NULL'))
                FROM Categories WHERE WorkspaceId={organization_id};
            SELECT CONCAT('transaction|',Id,'|',WorkspaceId,'|',COALESCE(CreatedByUserId,'NULL'),'|',Amount)
                FROM Transactions WHERE WorkspaceId={organization_id};
            SELECT CONCAT('budget|',Id,'|',WorkspaceId,'|',COALESCE(CreatedByUserId,'NULL'),'|',MonthlyLimit)
                FROM Budgets WHERE WorkspaceId={organization_id};
            SELECT CONCAT('goal|',Id,'|',WorkspaceId,'|',COALESCE(CreatedByUserId,'NULL'),'|',SavedAmount)
                FROM SavingGoals WHERE Id={goal_id};
            SELECT CONCAT('contribution|',Id,'|',SavingGoalId,'|',COALESCE(CreatedByUserId,'NULL'),'|',Amount)
                FROM SavingGoalContributions WHERE SavingGoalId={goal_id};
            SELECT CONCAT('notification|',Id,'|',COALESCE(ActorUserId,'NULL'))
                FROM Notifications WHERE Id={transfer_notice["id"]};
        """).splitlines(),
    }
    print("Deleted User evidence:", json.dumps(evidence), flush=True)
    transaction = qa.request(path + "/transactions", successor)[1][0]
    categories = qa.request(path + "/categories", successor)[1]
    update = {"name": "Renamed by the workspace owner", "rowVersion": categories[0]["rowVersion"]}
    category_path = path + f"/categories/{categories[0]['id']}"
    qa.check("Nullable response fields remain readable and do not give ordinary members edit access",
             goal["createdByUserId"] is None and transaction["createdByUserId"] is None and
             categories[0]["createdByUserId"] is None and
             after_contribution["createdByUserId"] is None and after_contribution["createdByUserName"] == "Deleted User" and
             qa.request(category_path, ordinary_member, update, method="PUT")[0] == 403 and
             qa.request(category_path, successor, update, method="PUT")[0] in {200, 204})


def verify_delete_rollback(admin, recipient_id):
    user, workspace, uid, credentials = qa.account()
    qa.financial_fixture(workspace, uid)
    status, organization, _, _ = qa.request("/api/workspaces", user, {"name": "QA rollback organization"})
    assert status == 201
    organization_id = organization["id"]
    qa.financial_fixture(organization_id, uid)
    qa.sql(f"""
        UPDATE WorkspaceMembers SET Role=1 WHERE WorkspaceId={organization_id} AND UserId='{uid}';
        INSERT INTO WorkspaceMembers (WorkspaceId,UserId,Role,JoinedAt)
            VALUES ({organization_id},'{recipient_id}',0,SYSUTCDATETIME());
        INSERT INTO Notifications (RecipientUserId,ActorUserId,Msg,CreatedAt,IsRead)
            VALUES ('{recipient_id}','{uid}',N'Rollback marker',SYSUTCDATETIME(),0);
    """)
    approval = approved_deletion(user, admin)
    qa.sql(f"""
        CREATE TABLE dbo.QaDeleteBlocker (UserId nvarchar(450) NOT NULL
            REFERENCES dbo.AspNetUsers(Id) ON DELETE NO ACTION);
        INSERT INTO dbo.QaDeleteBlocker (UserId) VALUES ('{uid}');
    """)
    try:
        failed = delete_account(user, credentials["password"], approval)
        qa.check("A final Identity failure rolls back attribution, notifications, personal data and the approval",
                 failed[0] == 500 and qa.count("AspNetUsers", f"Id='{uid}'") == 1 and
                 qa.count("Workspaces", f"Id={workspace}") == 1 and
                 qa.count("Transactions", f"WorkspaceId IN ({workspace},{organization_id}) AND CreatedByUserId='{uid}'") == 2 and
                 qa.count("Notifications", f"ActorUserId='{uid}' AND Msg=N'Rollback marker'") == 1 and
                 qa.count("ExportRequests", f"Id='{approval}' AND Status='approved'") == 1)
    finally:
        qa.sql("DROP TABLE dbo.QaDeleteBlocker")
    qa.check("An approved request can be retried after rollback",
             delete_account(user, credentials["password"], approval)[0] == 200)


def verify_cross_workspace_dependencies(admin, other_workspace, other_id):
    user, personal_id, uid, credentials = qa.account()
    qa.financial_fixture(personal_id, uid)
    qa.sql(f"""
        INSERT INTO Transactions (Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId)
            SELECT N'Outside dependency',1,'2025-11-01',1,Id,{other_workspace},'{other_id}'
            FROM Categories WHERE WorkspaceId={personal_id};
    """)
    approval = approved_deletion(user, admin)
    qa.check("A category used by a different workspace still blocks personal workspace deletion",
             delete_account(user, credentials["password"], approval)[0] == 409 and
             qa.count("Transactions", f"WorkspaceId={other_workspace} AND Name=N'Outside dependency'") == 1 and
             qa.count("Workspaces", f"Id={personal_id}") == 1)
    qa.sql(f"""
        DELETE FROM Transactions WHERE WorkspaceId={other_workspace} AND Name=N'Outside dependency';
        INSERT INTO Transactions (Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId)
            SELECT N'Foreign personal attribution',1,'2025-11-01',1,Id,{other_workspace},'{uid}'
            FROM Categories WHERE WorkspaceId={other_workspace};
    """)
    blocked = delete_account(user, credentials["password"], approval)
    qa.check("Financial data in someone else's personal workspace is left untouched",
             blocked[0] == 409 and b"another personal workspace" in blocked[3] and
             qa.count("Transactions", f"WorkspaceId={other_workspace} AND CreatedByUserId='{uid}'") == 1)
    qa.sql(f"DELETE FROM Transactions WHERE WorkspaceId={other_workspace} AND CreatedByUserId='{uid}'")


def verify_attribution_schema():
    matches = qa.sql("""
        SELECT fk.name FROM sys.foreign_key_columns fkc
        JOIN sys.foreign_keys fk ON fk.object_id=fkc.constraint_object_id
        JOIN sys.columns c ON c.object_id=fkc.parent_object_id AND c.column_id=fkc.parent_column_id
        WHERE fk.referenced_object_id=OBJECT_ID(N'dbo.AspNetUsers')
          AND c.name IN (N'CreatedByUserId',N'ActorUserId') AND c.is_nullable=1 AND fk.delete_referential_action=0;
    """)
    qa.check("Six attribution foreign keys are nullable with NO ACTION", len(matches.splitlines()) == 6)


if __name__ == "__main__":
    main()
