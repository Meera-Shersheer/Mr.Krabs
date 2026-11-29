"""Check personal report field scope and membership deletion on disposable SQL Server."""

import run as qa


def main():
    env = qa.setup()
    qa.migrate(env)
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
                 qa.request(qa.DELETION_REQUESTS, method="POST")[0] == 401 and
                 qa.request(qa.DELETION_REQUESTS, "invalid-token", method="POST")[0] == 401)
        admin_connection = qa.listen_for_privacy_events(admin)
        user_connection = qa.listen_for_privacy_events(user)
        replies = qa.race(lambda: qa.request(qa.DELETION_REQUESTS, user, method="POST"),
                          lambda: qa.request(qa.DELETION_REQUESTS, user, method="POST"))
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
                 qa.delete_account(user, password)[0] == 403 and qa.delete_account(user, password, deletion_id)[0] == 403 and
                 qa.decide(user, deletion_id)[0] == 403 and qa.count("AspNetUsers", f"Id='{uid}'") == 1)
        qa.check("A rejected deletion request cannot delete the account",
                 qa.decide(admin, deletion_id, "reject")[0] == 200 and qa.delete_account(user, password, deletion_id)[0] == 403)
        deletion_id = qa.approved_deletion(user, admin)
        qa.check("Approval leaves the account intact and is limited to the requesting user and purpose",
                 qa.count("AspNetUsers", f"Id='{uid}'") == 1 and qa.count("Transactions", f"CreatedByUserId='{uid}'") == 3 and
                 qa.delete_account(other, other_credentials["password"], deletion_id)[0] == 403 and
                 qa.decide(admin, own_request)[0] == 200 and qa.delete_account(user, password, own_request)[0] == 403 and
                 qa.download(user, deletion_id)[0] == qa.download(user, deletion_id, route=path)[0] == 404)
        qa.check("A revoked deletion approval cannot be used",
                 qa.decide(admin, deletion_id, "revoke")[0] == 200 and qa.delete_account(user, password, deletion_id)[0] == 403)
        expired_id = qa.approved_deletion(user, admin)
        qa.sql(f"UPDATE ExportRequests SET ExpiresAt=DATEADD(second,-1,SYSUTCDATETIME()) WHERE Id='{expired_id}'")
        qa.check("An expired approval leaves the account unchanged",
                 qa.delete_account(user, password, expired_id)[0] == 403 and qa.count("AspNetUsers", f"Id='{uid}'") == 1)
        status, row, _, _ = qa.request(qa.DELETION_REQUESTS, admin, method="POST")
        qa.check("An administrator cannot approve their own deletion request",
                 status == 201 and qa.decide(admin, row["id"])[0] == 403)

        member, member_workspace, member_uid, member_credentials = qa.account()
        qa.sql(f"""
            INSERT INTO WorkspaceMembers (WorkspaceId,UserId,Role,JoinedAt)
                VALUES ({organization_id},'{member_uid}',1,SYSUTCDATETIME());
            INSERT INTO Notifications (RecipientUserId,ActorUserId,Msg,CreatedAt,IsRead)
                VALUES ('{other_uid}','{member_uid}',N'Existing shared actor reference',SYSUTCDATETIME(),0);
        """)
        member_approval = qa.approved_deletion(member, admin)
        blocked = qa.delete_account(member, member_credentials["password"], member_approval)
        qa.check("Existing cross-account actor reference still safely blocks deletion",
                 blocked[0] == 409 and b"another user's notifications" in blocked[3] and
                 qa.count("AspNetUsers", f"Id='{member_uid}'") == 1 and
                 qa.count("Notifications", f"ActorUserId='{member_uid}' AND RecipientUserId='{other_uid}'") == 1 and
                 qa.count("ExportRequests", f"Id='{member_approval}' AND Status='approved'") == 1)
        qa.sql(f"DELETE FROM Notifications WHERE ActorUserId='{member_uid}' AND RecipientUserId='{other_uid}'")
        response = qa.delete_account(member, member_credentials["password"], member_approval)
        qa.check("Organization member with no shared dependencies can delete their account",
                 response[0] == 200 and qa.count("Workspaces", f"Id={member_workspace}") == 0 and
                 qa.count("WorkspaceMembers", f"WorkspaceId={organization_id} AND UserId='{member_uid}'") == 0 and
                 qa.count("Workspaces", f"Id={organization_id}") == 1 and
                 qa.count("Transactions", f"WorkspaceId={organization_id} AND CreatedByUserId='{other_uid}'") == 1)


if __name__ == "__main__":
    main()
