using System.Text.Json.Serialization;
using backend.Models;

namespace backend.Privacy;

internal sealed record FinancialExportData(
    [property: JsonPropertyName("transactions")] List<ExportTransaction> Transactions,
    [property: JsonPropertyName("userInfo")] ExportUser? UserInfo,
    [property: JsonPropertyName("categories")] List<ExportCategory> Categories,
    [property: JsonPropertyName("savingGoals")] List<ExportSavingGoal> SavingGoals,
    [property: JsonPropertyName("budgets")] List<ExportBudget> Budgets,
    [property: JsonPropertyName("contributions")] List<ExportContribution> Contributions);

internal sealed record ExportUser(string? FullName, string? Email);
internal sealed record ExportCategory(int Id, string Name);
internal sealed record ExportTransaction(int Id, string Name, decimal Amount, DateOnly Date, TransactionType Type, int CategoryId);
internal sealed record ExportSavingGoal(int Id, string Name, decimal SavedAmount, decimal TargetAmount);
internal sealed record ExportBudget(int Id, int CategoryId, decimal MonthlyLimit, DateOnly Date);
internal sealed record ExportContribution(int Id, int SavingGoalId, decimal Amount, DateOnly Date);
