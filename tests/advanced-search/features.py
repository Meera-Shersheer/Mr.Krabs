"""Run all four search routes on a new SQL Server fixture."""
import argparse
import os
from decimal import Decimal
from pathlib import Path
from urllib.parse import urlencode

import search as qa


def call(feature, workspace, token, **filters):
    return qa.request(qa.route(workspace, feature + "/search") + "?" + urlencode(filters), token)


def expect(feature, workspace, token, expected, **filters):
    reply = call(feature, workspace, token, **filters)
    return qa.ids(reply) == expected


def save(feature, workspace, token, **filters):
    path = qa.route(workspace, feature + "/search") + "?" + urlencode(filters)
    qa.save(feature + "-filtered", path, call(feature, workspace, token, **filters))


def names(table, workspace):
    return dict((name, int(key)) for key, name in (line.split("|", 1) for line in
        qa.sql(f"SELECT Id,Name FROM {table} WHERE WorkspaceId={workspace}").splitlines()))


def order(feature, workspace, token, key, rows):
    for direction in ("asc", "desc"):
        sorted_ids = sorted(sorted(rows), key=lambda row_id: rows[row_id],
                            reverse=direction == "desc")
        qa.check(f"{feature} {key} {direction} with ascending ID ties",
                 expect(feature, workspace, token, sorted_ids, sort=key, direction=direction))


def amount_search(workspace, token):
    case = lambda filters: call("transactions", workspace, token, **filters)
    actual = case({"minAmount":"12.34","maxAmount":"12.34","type":"Expense","sort":"date","direction":"asc"})
    amounts = qa.sql(f"SELECT Id FROM Transactions WHERE WorkspaceId={workspace} AND Amount=12.34 AND Type=1 ORDER BY Date,Id")
    qa.check("Transaction amount bounds include exact cents and combine with type and sorting",
             qa.ids(actual) == [int(value) for value in amounts.splitlines()] and actual[1]["totalPages"]==1)
    qa.check("Transaction one-sided bounds and zero lower bound",
             case({"minAmount":"900.50"})[1]["total"] == 1 and
             case({"minAmount":"0","maxAmount":"0.01"})[1]["total"] == 1 and
             case({"maxAmount":"0"})[1]["total"] == 0)
    for filters in ({"minAmount":"-0.01"},{"maxAmount":"-1"},{"minAmount":"1.001"},
                    {"maxAmount":"abc"},{"minAmount":"10","maxAmount":"9.99"},
                    {"maxAmount":"10000000000000000"}):
        qa.check(f"Invalid transaction amount {filters} is HTTP 400",case(filters)[0] == 400)
    qa.check("Maximum SQL decimal bind does not reject a valid upper limit",
             case({"maxAmount":"9999999999999999.99"})[1]["total"] == 6)
    save("transactions",workspace,token,minAmount="12.34",maxAmount="12.34",type="Expense",pageSize=1)


def categories(workspace, token, other_workspace, other_uid):
    cats = names("Categories", workspace)
    qa.check("Transaction-only categories are used",
             set(qa.ids(call("categories",workspace,token,used="true")))==
             {cats["Market"],cats["Transport"],cats["مستلزمات"]})
    qa.check("A category without transaction or budget references is unused",
             expect("categories",workspace,token,[cats["Unused"]],used="false"))
    qa.sql(f"""
      INSERT INTO Transactions(Name,Amount,Date,Type,CategoryId,WorkspaceId,CreatedByUserId)
      VALUES(N'Fixture wrong link',0.01,'2025-10-01',1,{cats['Unused']},{other_workspace},'{other_uid}');
      INSERT INTO Budgets(CategoryId,MonthlyLimit,Date,WorkspaceId,CreatedByUserId)
      VALUES({cats['Unused']},10,'2025-10-01',{other_workspace},'{other_uid}');
    """)
    reply = call("categories",workspace,token)
    expected_counts = {cats["Market"]:3,cats["Transport"]:2,cats["مستلزمات"]:1,cats["Unused"]:0}
    qa.check("Category usage counts only include transactions in the authorized workspace",
             {row["id"]:row["transactionCount"] for row in reply[1]["items"]}==expected_counts)
    qa.check("Foreign transaction and budget references cannot mark a category used",
             call("categories",workspace,token,used="true")[1]["total"]==3 and
             expect("categories",workspace,token,[cats["Unused"]],used="false"))
    qa.check("Category trim, case, Arabic and no-match",
             expect("categories",workspace,token,[cats["Market"]],q="  arKEt  ") and
             expect("categories",workspace,token,[cats["مستلزمات"]],q="مستل") and
             expect("categories",workspace,token,[],q="[%'"))
    order("categories",workspace,token,"transactionCount",expected_counts)
    for direction in ("asc","desc"):
        expected=[int(i) for i in qa.sql(
            f"SELECT Id FROM Categories WHERE WorkspaceId={workspace} ORDER BY Name {direction},Id").splitlines()]
        qa.check(f"Category names respect SQL collation {direction}",
                 expect("categories",workspace,token,expected,sort="name",direction=direction))
    params = dict(used="true",sort="transactionCount",direction="desc",page=2,pageSize=1)
    selected = call("categories",workspace,token,**params)
    qa.check("Filtered category metadata use the usage filter",
             qa.ids(selected)==[cats["Transport"]] and selected[1]["total"]==3 and selected[1]["totalPages"]==3)
    qa.check("Category boolean parser rejects other values",call("categories",workspace,token,used="1")[0]==400)
    save("categories",workspace,token,**params)


def goal_fixture(workspace, uid):
    qa.sql(f"""
      INSERT INTO SavingGoals(Name,TargetAmount,SavedAmount,WorkspaceId,CreatedByUserId)
      VALUES(N'Travel plan',100,25,{workspace},'{uid}'),
            (N'Travel done',100,100,{workspace},'{uid}'),
            (N'Emergency',20,0,{workspace},'{uid}'),
            (N'رحلة',300,100,{workspace},'{uid}'),
            (N'Café الهدف',75,75,{workspace},'{uid}'),
            (N'Round test',3,1,{workspace},'{uid}');
      INSERT INTO SavingGoalContributions(SavingGoalId,CreatedByUserId,Amount,Date)
      SELECT Id,'{uid}',SavedAmount,'2025-10-11' FROM SavingGoals WHERE WorkspaceId={workspace} AND SavedAmount>0;
    """)
    return names("SavingGoals",workspace)


def goals(workspace, token, uid):
    by_name = goal_fixture(workspace,uid)
    feature = "saving-goals"
    data = {int(i): (Decimal(target), Decimal(saved)) for i,target,saved in
        (line.split("|") for line in qa.sql(
            f"SELECT Id,TargetAmount,SavedAmount FROM SavingGoals WHERE WorkspaceId={workspace}").splitlines())}
    completed={key for key,(target,saved) in data.items() if saved>=target}
    active=data.keys()-completed
    reply=call(feature,workspace,token)
    qa.check("Goal calculated values agree with database cents and contribution history",
        reply[1]["total"]==6 and all(
        Decimal(str(row["remainingAmount"]))==data[row["id"]][0]-data[row["id"]][1] and
        abs(Decimal(str(row["completionPercentage"]))-100*data[row["id"]][1]/data[row["id"]][0])<Decimal("0.0001")
        for row in reply[1]["items"]))
    qa.check("Goal status is partitioned by the stored target and saved amount",
             set(qa.ids(call(feature,workspace,token,status="completed")))==completed and
             set(qa.ids(call(feature,workspace,token,status="active")))==active)
    qa.check("Goal name trim, Arabic, English, accent and no-match",
             set(qa.ids(call(feature,workspace,token,q="  TRAVel ")))=={by_name["Travel plan"],by_name["Travel done"]} and
             expect(feature,workspace,token,[by_name["رحلة"]],q="رحل") and
             expect(feature,workspace,token,[by_name["Café الهدف"]],q="CAFÉ") and
             expect(feature,workspace,token,[],q="no results"))
    for filters, expected in [
        ({"minTargetAmount":"100","maxTargetAmount":"100"},{by_name["Travel plan"],by_name["Travel done"]}),
        ({"minSavedAmount":"100","maxSavedAmount":"100"},{by_name["Travel done"],by_name["رحلة"]}),
        ({"minRemainingAmount":"75","maxRemainingAmount":"75"},{by_name["Travel plan"]}),
        ({"minCompletionPercentage":"33.33","maxCompletionPercentage":"33.34"},{by_name["رحلة"],by_name["Round test"]}),
        ({"minCompletionPercentage":"100","maxCompletionPercentage":"100"},completed)]:
        qa.check(f"Goal boundary filters {filters}",
                 set(qa.ids(call(feature,workspace,token,**filters)))==expected)
    for key, getter in (("targetAmount",lambda a,b:a),("savedAmount",lambda a,b:b),
                       ("remainingAmount",lambda a,b:a-b),("completionPercentage",lambda a,b:b/a)):
        order(feature,workspace,token,key,{row_id:getter(*amounts) for row_id,amounts in data.items()})
    for direction in ("asc","desc"):
        expected=[int(i) for i in qa.sql(
            f"SELECT Id FROM SavingGoals WHERE WorkspaceId={workspace} ORDER BY Name {direction},Id").splitlines()]
        qa.check(f"Goal names obey SQL collation {direction}",
                 expect(feature,workspace,token,expected,sort="name",direction=direction))
    combined = dict(q="travel",status="active",minTargetAmount="99.99",minSavedAmount="24.99",
                    minRemainingAmount="75",maxCompletionPercentage="25",pageSize=1)
    reply = call(feature,workspace,token,**combined)
    qa.check("Goal combined range and status filters page whole goals only",
             qa.ids(reply)==[by_name["Travel plan"]] and reply[1]["total"]==1 and
             "contributions" not in reply[1]["items"][0])
    save(feature,workspace,token,**combined)
    for filters in ({"status":"paused"},{"maxTargetAmount":"-1"},{"minSavedAmount":"1.001"},
                    {"minRemainingAmount":"10","maxRemainingAmount":"9.99"},{"maxCompletionPercentage":"100.01"},
                    {"minCompletionPercentage":"-0.01"},{"minTargetAmount":"10000000000000000"}):
        qa.check(f"Invalid goal filters {filters} return 400",call(feature,workspace,token,**filters)[0]==400)


def budgets(workspace, token, uid, other_workspace):
    cats=names("Categories",workspace)
    feature="budgets"
    qa.sql(f"""
      INSERT INTO Budgets(CategoryId,MonthlyLimit,Date,WorkspaceId,CreatedByUserId)
      VALUES({cats['Market']},20,'2025-10-01',{workspace},'{uid}'),
            ({cats['Market']},100,'2025-11-01',{workspace},'{uid}'),
            ({cats['Transport']},12.34,'2025-10-15',{workspace},'{uid}'),
            ({cats['Transport']},20,'2025-11-01',{workspace},'{uid}'),
            ({cats['مستلزمات']},0.1,'2025-10-31',{workspace},'{uid}'),
            ({cats['Unused']},10,'2025-12-01',{workspace},'{uid}');
    """)
    both = call("categories",workspace,token,q="Market",used="true")
    qa.check("A category referenced by transactions and a budget is used",
             qa.ids(both)==[cats["Market"]] and both[1]["items"][0]["transactionCount"]==3)
    budget_only = call("categories",workspace,token,q="Unused",used="true")
    qa.check("A budget-only category is used and still has a zero transaction count",
             qa.ids(budget_only)==[cats["Unused"]] and budget_only[1]["items"][0]["transactionCount"]==0 and
             expect("categories",workspace,token,[],q="Unused",used="false"))
    qa.save("categories-budget-only",qa.route(workspace,"categories/search")+"?q=Unused&used=true",budget_only)
    result=call(feature,workspace,token)[1]["items"]
    index = {(row["categoryId"],row["date"]):row["id"] for row in result}
    expenses={}
    for category, month, typ, amount in (row.split("|") for row in qa.sql(
        f"SELECT CategoryId,CONVERT(char(7),Date,23),Type,Amount FROM Transactions WHERE WorkspaceId={workspace}").splitlines()):
        if typ=="1":
            key=(int(category),month)
            expenses[key]=expenses.get(key,Decimal(0))+Decimal(amount)
    budgets_by_id={}
    for row in result:
        limit=Decimal(str(row["monthlyLimit"]))
        spent=expenses.get((row["categoryId"],row["date"][:7]),Decimal(0))
        budgets_by_id[row["id"]]=(limit,spent,limit-spent,100*spent/limit)
    qa.check("Budget results preserve exact monthly expenses, signed remaining, usage and status",
        len(result)==6 and all(
        abs(Decimal(str(row["usagePercentage"]))-budgets_by_id[row["id"]][3])<Decimal("0.0001") and
        Decimal(str(row["amountSpent"]))==budgets_by_id[row["id"]][1] and
        Decimal(str(row["remainingAmount"]))==budgets_by_id[row["id"]][2] and
        row["status"]==("overspent" if budgets_by_id[row["id"]][2]<0 else "onTrack") for row in result))
    qa.check("Budget status includes exact-limit and zero-spent rows on track",
        expect(feature,workspace,token,[index[(cats["Market"],"2025-10-01")]],status="overspent") and
        call(feature,workspace,token,status="onTrack")[1]["total"]==5 and
        call(feature,workspace,token,maxSpent="0")[1]["total"]==2)
    for filters, count in (
        ({"q":"  marKEt "},2),({"q":"مستل"},1),({"q":"no match"},0),
        ({"categoryId":cats["Transport"]},2),({"month":"2025-10"},3),
        ({"startMonth":"2025-11","endMonth":"2025-12"},3),
        ({"startMonth":"2025-12"},1),({"endMonth":"2025-10"},3),
        ({"minLimit":"20","maxLimit":"20"},2),({"minSpent":"12.34","maxSpent":"12.34"},1),
        ({"minRemainingAmount":"-4.68","maxRemainingAmount":"-4.68"},1)):
        qa.check(f"Budget individual filters {filters}",call(feature,workspace,token,**filters)[1]["total"]==count)
    for key, index_value in (("limit",0),("spent",1),("remainingAmount",2),("usagePercentage",3)):
        order(feature,workspace,token,key,{bi:figures[index_value] for bi,figures in budgets_by_id.items()})
    order(feature,workspace,token,"month",{row["id"]:row["date"][:7] for row in result})
    for direction in ("asc","desc"):
        expected=[int(i) for i in qa.sql(f"SELECT b.Id FROM Budgets b JOIN Categories c ON b.CategoryId=c.Id "
            f"WHERE b.WorkspaceId={workspace} ORDER BY c.Name {direction},b.Id").splitlines()]
        qa.check(f"Budget category ordering follows SQL collation {direction}",
                 expect(feature,workspace,token,expected,sort="categoryName",direction=direction))
    params=dict(categoryId=cats["Market"],q="market",month="2025-10",minLimit="20",
                minSpent="24.68",maxRemainingAmount="-4.68",status="overspent",sort="spent",pageSize=1)
    qa.check("Budgets combine all filter families with the filtered count",
             call(feature,workspace,token,**params)[1]["total"]==1)
    save(feature,workspace,token,**params)
    legacy_path=qa.route(workspace,"budgets")
    _, legacy, _ = qa.request(legacy_path,token)
    old_fields={"id","categoryId","categoryName","date","monthlyLimit","amountSpent","remainingAmount","rowVersion"}
    qa.check("Budget normal list and item keep original array fields and financial numbers",
             {row["id"]:row for row in legacy}=={row["id"]:{k:row[k] for k in old_fields} for row in result} and
             all(qa.request(legacy_path+"/"+str(row["id"]),token)[1]==row for row in legacy))
    for filters in ({"month":"2025-13"},{"month":"2025-1"},{"month":"2025-10-01"},
                    {"month":"2025-10","startMonth":"2025-01"},{"startMonth":"2026-01","endMonth":"2025-10"},
                    {"status":"unknown"},{"minLimit":"-1"},{"maxSpent":"1.001"},
                    {"minRemainingAmount":"1","maxRemainingAmount":"0"},
                    {"categoryId":names("Categories",other_workspace)["Market"]}):
        qa.check(f"Invalid budget filters {filters} return 400",call(feature,workspace,token,**filters)[0]==400)
    qa.check("Upper calendar limit and omitted month are handled safely",
             call(feature,workspace,token,endMonth="9999-12")[1]["total"]==6 and
             call(feature,workspace,token,month="")[1]["total"]==6)
    foreign = names("Categories",other_workspace)["Market"]
    budget_id = index[(cats["Unused"],"2025-12-01")]
    qa.sql(f"UPDATE Budgets SET CategoryId={foreign} WHERE Id={budget_id}")
    error = call(feature,workspace,token,q="Market")
    qa.check("Broken budget category links fail closed without returning foreign category names or metadata",
             error[0]==409 and "Market" not in str(error[1]) and "total" not in str(error[1]))
    qa.sql(f"UPDATE Budgets SET CategoryId={cats['Unused']} WHERE Id={budget_id}")


def common_routes(workspace, token, other, other_uid, empty_token, empty_workspace):
    org_status, org, _ = qa.request("/api/workspaces", token, {"name":"Search permissions fixture"})
    assert org_status==201
    org_id=org["id"]
    owner_id=qa.sql(f"SELECT UserId FROM WorkspaceMembers WHERE WorkspaceId={org_id}")
    org_category=qa.fixture(org_id,owner_id)
    goal_fixture(org_id,owner_id)
    qa.sql(f"""INSERT INTO Budgets(CategoryId,MonthlyLimit,Date,WorkspaceId,CreatedByUserId)
            VALUES({org_category},20,'2025-10-01',{org_id},'{owner_id}');""")
    qa.sql(f"INSERT INTO WorkspaceMembers(WorkspaceId,UserId,Role,JoinedAt) VALUES({org_id},'{other_uid}',1,SYSUTCDATETIME())")
    for feature in ("transactions","categories","saving-goals","budgets"):
        qa.check(f"{feature} empty workspace has no records, pages, or data from the other workspaces",
                 call(feature,empty_workspace,empty_token)[1]=={"page":1,"pageSize":25,"total":0,"totalPages":0,"items":[]})
        qa.check(f"{feature} rejects unauthenticated, bad tokens and non-member requests",
                 call(feature,workspace,None)[0]==401 and call(feature,workspace,"invalid-token")[0]==401 and
                 (denied:=call(feature,workspace,other,q="ABC",page=2))[0]==403 and
                 not isinstance(denied[1],dict))
        qa.check(f"{feature} invalid or nonexistent workspace returns 400 or 404 without a search result",
                 call(feature,2147483647,token)[0]==404 and call(feature,0,token)[0]==404 and
                 call(feature,"invalid",token)[0] in (400,404))
        qa.check(f"{feature} organization members and owners see the same scoped data",
                 (member:=call(feature,org_id,other,pageSize=1))[0]==200 and
                 member[1]["total"] > 0 and member[1]==call(feature,org_id,token,pageSize=1)[1])
        for params in ({"page":0},{"page":-1},{"page":10001},{"page":2147483648},
                       {"pageSize":0},{"pageSize":101},{"q":"x"*101},{"direction":"sideways"},{"sort":"unknown"}):
            qa.check(f"{feature} invalid pagination or text {params} returns 400",
                     call(feature,workspace,token,**params)[0]==400)
        first = call(feature,workspace,token,pageSize=2)
        groups=[call(feature,workspace,token,page=page,pageSize=2) for page in range(1,first[1]["totalPages"]+2)]
        qa.check(f"{feature} first/middle/last/beyond paging preserves totals and unique IDs",
                 sum([qa.ids(page) for page in groups],[])==qa.ids(call(feature,workspace,token)) and
                 all(page[1]["total"]==first[1]["total"] and
                     page[1]["totalPages"]==first[1]["totalPages"] for page in groups) and qa.ids(groups[-1])==[] and
                 qa.ids(call(feature,workspace,token,page=10000,pageSize=100))==[])
    qa.sql(f"DELETE FROM WorkspaceMembers WHERE WorkspaceId={org_id} AND UserId='{other_uid}'")
    for feature in ("transactions","categories","saving-goals","budgets"):
        qa.check(f"{feature} blocks a removed member from filtered searches and counts",
                 call(feature,org_id,other,q="Market",page=2,pageSize=1)[0]==403)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--evidence",type=Path)
    args=parser.parse_args()
    qa.EVIDENCE=args.evidence
    if args.evidence:
        args.evidence.mkdir(parents=True,exist_ok=True)
    with qa.server() as log:
        token,workspace,uid=qa.account()
        other,other_workspace,other_uid=qa.account()
        empty_token,empty_workspace,_=qa.account()
        qa.fixture(workspace,uid)
        qa.fixture(other_workspace,other_uid)
        amount_search(workspace,token)
        categories(workspace,token,other_workspace,other_uid)
        goals(workspace,token,uid)
        budgets(workspace,token,uid,other_workspace)
        common_routes(workspace,token,other,other_uid,empty_token,empty_workspace)
        if qa.EVIDENCE:
            for feature, params in (("categories", {"used":"true","sort":"transactionCount"}),
                                    ("saving-goals", {"status":"active","minCompletionPercentage":20}),
                                    ("budgets", {"minSpent":10,"sort":"usagePercentage"})):
                offset = os.fstat(log.fileno()).st_size
                assert call(feature,workspace,token,pageSize=2,**params)[0]==200
                sql = os.pread(log.fileno(),os.fstat(log.fileno()).st_size-offset,offset).decode()
                qa.check(f"{feature} emits SQL-side counting, ordering and pagination",
                         "COUNT(*)" in sql and "ORDER BY" in sql and "FETCH NEXT" in sql and
                         0 < sql.count("Executed DbCommand") <= 7)
                (qa.EVIDENCE / (feature+"-ef-sql.txt")).write_text(sql)


if __name__=="__main__":
    main()
