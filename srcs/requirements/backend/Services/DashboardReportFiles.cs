using System.Globalization;
using System.Text;
using backend.Dtos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace backend.Services;

internal static class DashboardReportFiles
{
    static DashboardReportFiles()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.UseSystemFonts = true;
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = true;
    }

    public static byte[] WriteCsv(DashboardReportDto report, string? selectedCategoryName)
    {
        var csv = new StringBuilder("section,label,category_id,start_date,end_date,income,expenses,balance,amount,percentage\r\n");
        void AddRow(string section, string label, int? categoryId = null, DateOnly? start = null, DateOnly? end = null,
            decimal? income = null, decimal? expenses = null, decimal? balance = null, decimal? amount = null, decimal? percentage = null)
        {
            csv.Append(CultureInfo.InvariantCulture,
                $"{section},{SafeCsvText(label)},{categoryId},{start:yyyy-MM-dd},{end:yyyy-MM-dd},{income},{expenses},{balance},{amount},{percentage}\r\n");
        }

        AddRow("summary", "report", report.CategoryId, report.StartDate, report.EndDate, report.Income, report.Expense, report.Balance);
        if (selectedCategoryName is not null)
            AddRow("filter", selectedCategoryName, report.CategoryId);
        AddRow("summary", "opening_balance", amount: report.OpeningBalance);
        AddRow("summary", "net_change", amount: report.NetChange);
        AddRow("summary", "workspace_balance", amount: report.WorkspaceBalance);
        AddRow("summary", "allocated_to_saving_goals", amount: report.AllocatedToSavingGoals);
        AddRow("summary", "available_to_spend", amount: report.AvailableToSpend);
        for (var i = 0; i < report.IncomeVsExpenses.Count; i++)
        {
            var period = report.IncomeVsExpenses[i];
            AddRow("period", report.Granularity, report.CategoryId, period.StartDate, period.EndDate, period.Income, period.Expense, report.RunningBalance[i].Balance);
        }
        foreach (var category in report.ExpensesByCategory)
            AddRow("expense_category", category.Name, category.CategoryId, amount: category.Expense, percentage: category.Percentage);

        var top = report.ActivityInsights.TopSpendingCategory;
        AddRow("top_spending_category", top?.Name ?? "none", top?.CategoryId, amount: top?.Expense, percentage: top?.Percentage);
        AddRow("insight", "completed_saving_goals", amount: report.ActivityInsights.CompletedSavingGoals);
        AddRow("insight", "active_saving_goals", amount: report.ActivityInsights.ActiveSavingGoals);
        AddRow("insight", "budgets_on_track", amount: report.ActivityInsights.BudgetsOnTrack);
        AddRow("insight", "transaction_count", amount: report.ActivityInsights.TransactionCount);
        AddRow("insight", "category_count", amount: report.ActivityInsights.CategoryCount);
        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    private static string SafeCsvText(string value)
    {
        var formulaCheck = value.TrimStart();
        if (formulaCheck.Length > 0 && formulaCheck[0] is '=' or '+' or '-' or '@')
            value = $"'{value}";

        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    public static byte[] WritePdf(DashboardReportDto report, string? selectedCategoryName)
    {
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(style => style.FontSize(10)
                .FontFamily("Lato", "Noto Sans", "Noto Sans Arabic", "Noto Sans CJK SC"));
            page.Header().PaddingBottom(10).Text("Financial tracker dashboard").Bold().FontSize(17);
            page.Footer().AlignRight().Text(text =>
            {
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" of ");
                text.TotalPages();
            });

            page.Content().Column(column =>
            {
                column.Spacing(4);
                column.Item().Text(FormattableString.Invariant($"Range: {report.StartDate:yyyy-MM-dd} to {report.EndDate:yyyy-MM-dd}"));
                if (selectedCategoryName is null)
                    column.Item().Text("All categories");
                else
                {
                    column.Item().Text(FormattableString.Invariant($"Category ID: {report.CategoryId}"));
                    column.Item().Text(selectedCategoryName);
                }

                column.Item().Text(FormattableString.Invariant($"Income: {report.Income}   Expenses: {report.Expense}   Balance: {report.Balance}"));
                column.Item().Text(FormattableString.Invariant($"Opening balance: {report.OpeningBalance}   Net change: {report.NetChange}"));
                column.Item().Text(FormattableString.Invariant($"Workspace balance: {report.WorkspaceBalance}"));
                column.Item().Text(FormattableString.Invariant($"Allocated to saving goals: {report.AllocatedToSavingGoals}   Available to spend: {report.AvailableToSpend}"));
                column.Item().PaddingTop(6).Text("Activity insights").Bold();
                var top = report.ActivityInsights.TopSpendingCategory;
                if (top is null)
                    column.Item().Text("Top spending: none");
                else
                    column.Item().Text(FormattableString.Invariant($"Top spending: {top.Name}   {top.Expense}"));
                column.Item().Text(FormattableString.Invariant($"Completed saving goals: {report.ActivityInsights.CompletedSavingGoals}   Active saving goals: {report.ActivityInsights.ActiveSavingGoals}"));
                column.Item().Text(FormattableString.Invariant($"Budgets on track: {report.ActivityInsights.BudgetsOnTrack}   Transactions: {report.ActivityInsights.TransactionCount}   Categories: {report.ActivityInsights.CategoryCount}"));

                column.Item().PaddingTop(6).Text($"Periods by {report.Granularity}   Income / Expenses / Running balance").Bold();
                for (var i = 0; i < report.IncomeVsExpenses.Count; i++)
                {
                    var period = report.IncomeVsExpenses[i];
                    column.Item().Text(FormattableString.Invariant(
                        $"{period.StartDate:yyyy-MM-dd} to {period.EndDate:yyyy-MM-dd}   {period.Income} / {period.Expense} / {report.RunningBalance[i].Balance}"));
                }

                column.Item().PaddingTop(6).Text("Expense distribution by category").Bold();
                foreach (var category in report.ExpensesByCategory)
                {
                    // Leave room for a new category, then let long labels continue onto the next page.
                    column.Item().EnsureSpace(28).Column(item =>
                    {
                        item.Item().Text(category.Name);
                        item.Item().Text(FormattableString.Invariant($"{category.Expense}   {category.Percentage:0.##}%"));
                    });
                }
            });
        })).GeneratePdf();
    }
}
