namespace backend.Dtos;

internal sealed record DashboardPeriod(DateOnly StartDate, DateOnly EndDate, decimal Income, decimal Expense);
internal sealed record BalancePoint(DateOnly Date, decimal Balance);
internal sealed record CategoryTotal(int CategoryId, string Name, decimal Expense, decimal Percentage);
internal sealed record DashboardCategory(int CategoryId, string Name);
internal sealed record DashboardInsights(CategoryTotal? TopSpendingCategory, int CompletedSavingGoals, int ActiveSavingGoals,
    int BudgetsOnTrack, int TransactionCount, int CategoryCount);

internal sealed record DashboardSummary(decimal TotalIncome, decimal TotalExpenses, decimal TotalBalance, decimal TotalSavings)
{
    public decimal AvailableToSpend => TotalBalance - TotalSavings;
}

internal sealed record DashboardCharts(IReadOnlyList<DashboardPeriod> IncomeVsExpenses, IReadOnlyList<BalancePoint> RunningBalance,
    IReadOnlyList<CategoryTotal> ExpensesByCategory);

internal sealed record DashboardReportDto(DateOnly StartDate, DateOnly EndDate, int? CategoryId, string Granularity,
    DashboardSummary Summary, DashboardCharts Charts, DashboardInsights ActivityInsights, IReadOnlyList<DashboardCategory> CategoryOptions)
{
    public string TransactionScope => CategoryId.HasValue ? "category" : "workspace";
    public string SavingsScope => "workspace";
}
