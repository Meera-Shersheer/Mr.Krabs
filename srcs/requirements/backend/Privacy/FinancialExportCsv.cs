using System.Globalization;
using System.Text;
using backend.Models;

namespace backend.Privacy;

internal static class FinancialExportCsv
{
    public static byte[] Write(FinancialExportData data)
    {
        var csv = new StringBuilder("record_type,id,name,amount,date,transaction_type,category_id,saving_goal_id,saved_amount\r\n");
        foreach (var category in data.Categories)
            AppendRecord(csv, "category", category.Id, SafeText(category.Name));
        foreach (var transaction in data.Transactions)
            AppendRecord(csv, "transaction", transaction.Id, SafeText(transaction.Name), transaction.Amount, transaction.Date, transaction.Type, transaction.CategoryId);
        foreach (var goal in data.SavingGoals)
            AppendRecord(csv, "saving_goal", goal.Id, SafeText(goal.Name), goal.TargetAmount, savedAmount: goal.SavedAmount);
        foreach (var budget in data.Budgets)
            AppendRecord(csv, "budget", budget.Id, null, budget.MonthlyLimit, budget.Date, categoryId: budget.CategoryId);
        foreach (var contribution in data.Contributions)
            AppendRecord(csv, "contribution", contribution.Id, null, contribution.Amount, contribution.Date, goalId: contribution.SavingGoalId);

        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    private static void AppendRecord(StringBuilder csv, string type, int id, string? name, decimal? amount = null,
        DateOnly? date = null, TransactionType? transactionType = null, int? categoryId = null, int? goalId = null,
        decimal? savedAmount = null)
    {
        csv.Append(type).Append(',')
            .Append(id).Append(',')
            .Append(name).Append(',')
            .Append(amount?.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
            .Append(transactionType).Append(',')
            .Append(categoryId).Append(',')
            .Append(goalId).Append(',')
            .Append(savedAmount?.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
    }

    private static string SafeText(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        // Prefix text that spreadsheet apps may interpret as a formula, even after leading spaces.
        var trimmed = value.TrimStart();
        bool startsWithControlCharacter = value[0] is '\t' or '\r' or '\n';
        bool startsWithFormulaMarker = trimmed.Length > 0 &&
            trimmed[0] is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠';
        if (startsWithControlCharacter || startsWithFormulaMarker)
            value = "'" + value;

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
