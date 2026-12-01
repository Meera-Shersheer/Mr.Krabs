namespace backend.Dtos;

internal sealed record DashboardPeriod(DateOnly StartDate, DateOnly EndDate, decimal Income, decimal Expense);
internal sealed record BalancePoint(DateOnly Date, decimal Balance);
internal sealed record CategoryTotal(int CategoryId, string Name, decimal Expense, decimal Percentage);
internal sealed record DashboardCategory(int CategoryId, string Name);
internal sealed record DashboardInsights(CategoryTotal? TopSpendingCategory, int CompletedSavingGoals, int ActiveSavingGoals,
    int BudgetsOnTrack, int TransactionCount, int CategoryCount);

internal sealed record DashboardReportDto(DateOnly StartDate, DateOnly EndDate, int? CategoryId, string Granularity,
    decimal Income, decimal Expense, decimal OpeningBalance, decimal WorkspaceBalance, decimal AllocatedToSavingGoals,
    IReadOnlyList<DashboardPeriod> IncomeVsExpenses, IReadOnlyList<BalancePoint> RunningBalance,
    IReadOnlyList<CategoryTotal> ExpensesByCategory, DashboardInsights ActivityInsights, IReadOnlyList<DashboardCategory> CategoryOptions)
{
    public string TransactionScope => CategoryId.HasValue ? "category" : "workspace";
    public string SavingsScope => "workspace";
    public decimal NetChange => Income - Expense;
    public decimal Balance => OpeningBalance + NetChange;
    public decimal AvailableToSpend => WorkspaceBalance - AllocatedToSavingGoals;
}
