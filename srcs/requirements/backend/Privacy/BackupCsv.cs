using backend.DTOs;
using System.Globalization;
using System.Text;

namespace backend.Privacy;

internal static class BackupCsv
{
    public static byte[] Write(BackupContents backup)
    {
        var csv = new StringBuilder("record_type,id,name,amount,date,transaction_type,category_id,saving_goal_id,saved_amount\r\n");
        foreach (var row in backup.Categories)
            Append(csv, "category", row.Id, SafeText(row.Name));
        foreach (var row in backup.Transactions)
            Append(csv, "transaction", row.Id, SafeText(row.Name), row.Amount, row.Date, row.Type, row.CategoryId);
        foreach (var row in backup.SavingGoals)
            Append(csv, "saving_goal", row.Id, SafeText(row.Name), row.TargetAmount, savedAmount: row.SavedAmount);
        foreach (var row in backup.Budgets)
            Append(csv, "budget", row.Id, null, row.MonthlyLimit, row.Date, categoryId: row.CategoryId);
        foreach (var row in backup.Contributions)
            Append(csv, "contribution", row.Id, null, row.Amount, row.Date, goalId: row.SavingGoalId);

        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    private static void Append(StringBuilder csv, string type, int? id, string? name, decimal? amount = null,
        DateOnly? date = null, object? transactionType = null, int? categoryId = null, int? goalId = null,
        decimal? savedAmount = null)
    {
        csv.Append(type).Append(',').Append(id).Append(',').Append(name).Append(',')
            .Append(amount?.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
            .Append(transactionType).Append(',').Append(categoryId).Append(',').Append(goalId).Append(',')
            .Append(savedAmount?.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
    }

    private static string SafeText(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var trimmed = value.TrimStart();
        if (value[0] is '\t' or '\r' or '\n' ||
            (trimmed.Length > 0 && trimmed[0] is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠'))
            value = "'" + value;

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
