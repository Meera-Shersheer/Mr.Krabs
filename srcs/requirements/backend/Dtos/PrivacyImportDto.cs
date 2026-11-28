using backend.Models;

namespace backend.DTOs;

public class ImportCategory
{
    public int? Id { get; set; }
    public string? Name { get; set; }
}

public class ImportTransaction
{
    public int? Id { get; set; }
    public string? Name { get; set; }
    public decimal? Amount { get; set; }
    public DateOnly? Date { get; set; }
    public TransactionType? Type { get; set; }
    public int? CategoryId { get; set; }
}

public class ImportSavingGoal
{
    public int? Id { get; set; }
    public string? Name { get; set; }
    public decimal? TargetAmount { get; set; }
    public decimal? SavedAmount { get; set; }
}

public class ImportBudget
{
    public int? Id { get; set; }
    public int? CategoryId { get; set; }
    public decimal? MonthlyLimit { get; set; }
    public DateOnly? Date { get; set; }
}

public class ImportContribution
{
    public int? Id { get; set; }
    public int? SavingGoalId { get; set; }
    public decimal? Amount { get; set; }
    public DateOnly? Date { get; set; }
}

internal sealed record BackupContents(
    string SourceNamespace,
    List<ImportCategory> Categories,
    List<ImportTransaction> Transactions,
    List<ImportSavingGoal> SavingGoals,
    List<ImportBudget> Budgets,
    List<ImportContribution> Contributions);
