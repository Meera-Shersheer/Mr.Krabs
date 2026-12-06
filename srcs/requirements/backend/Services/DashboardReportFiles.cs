using System.Globalization;
using System.Text;
using backend.Dtos;

namespace backend.Services;

internal static class DashboardReportFiles
{
    public static byte[] WriteCsv(DashboardReportDto report, string? selectedCategoryName)
    {
        var csv = new StringBuilder();
        void Row(params string[] cells) => csv.AppendJoin(',', cells).Append("\r\n");

        Row("Penny - Dashboard Report");
        Row();
        Row("Report Information");
        Row("Start Date", FormatDate(report.StartDate));
        Row("End Date", FormatDate(report.EndDate));
        Row("Category", selectedCategoryName is null ? "All Categories" : CsvHelper.SafeText(selectedCategoryName));
        if (selectedCategoryName is not null)
        {
            Row("Transactions and Running Balance Scope", "Selected Category");
            Row("Balance and Savings Scope", "Entire Workspace");
        }

        var summary = report.Summary;
        Row();
        Row("Financial Summary");
        Row("Description", "Amount");
        Row("Total Income", FormatMoney(summary.TotalIncome));
        Row("Total Expenses", FormatMoney(summary.TotalExpenses));
        Row("Total Balance", FormatMoney(summary.TotalBalance));
        Row("Total Savings", FormatMoney(summary.TotalSavings));
        Row("Available to Spend", FormatMoney(summary.AvailableToSpend));

        Row();
        Row("Financial Overview");
        Row("Period Start", "Period End", "Income", "Expenses", "Running Balance");
        for (var i = 0; i < report.Charts.IncomeVsExpenses.Count; i++)
        {
            var period = report.Charts.IncomeVsExpenses[i];
            Row(FormatDate(period.StartDate), FormatDate(period.EndDate), FormatMoney(period.Income),
                FormatMoney(period.Expense), FormatMoney(report.Charts.RunningBalance[i].Balance));
        }

        Row();
        Row("Expenses by Category");
        Row("Category", "Amount", "Percentage");
        foreach (var category in report.Charts.ExpensesByCategory)
            Row(CsvHelper.SafeText(category.Name), FormatMoney(category.Expense), FormatPercentage(category.Percentage));

        var insights = report.ActivityInsights;
        var top = insights.TopSpendingCategory;
        Row();
        Row("Activity Insights");
        Row("Insight", "Value");
        Row("Top Spending Category", top is null ? "None" : CsvHelper.SafeText(top.Name));
        Row("Top Spending Amount", FormatMoney(top?.Expense ?? 0m));
        Row("Top Spending Percentage", FormatPercentage(top?.Percentage ?? 0m));
        Row("Completed Saving Goals", insights.CompletedSavingGoals.ToString(CultureInfo.InvariantCulture));
        Row("Active Saving Goals", insights.ActiveSavingGoals.ToString(CultureInfo.InvariantCulture));
        Row("Budgets on Track", insights.BudgetsOnTrack.ToString(CultureInfo.InvariantCulture));
        Row("Total Transactions", insights.TransactionCount.ToString(CultureInfo.InvariantCulture));
        Row("Total Categories", insights.CategoryCount.ToString(CultureInfo.InvariantCulture));
        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string FormatMoney(decimal amount) => amount.ToString("F3", CultureInfo.InvariantCulture);
    private static string FormatPercentage(decimal value) => value.ToString("F2", CultureInfo.InvariantCulture) + "%";
}
