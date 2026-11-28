using System.Globalization;
using System.Text.Json;
using backend.DTOs;

namespace backend.Privacy;

internal static class BackupValidation
{
    private static readonly JsonSerializerOptions ImportOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static bool TryGetArray(JsonElement data, string propertyName, out JsonElement array)
    {
        return data.TryGetProperty(propertyName, out array)
            && array.ValueKind == JsonValueKind.Array;
    }

    private static bool FitsFinancialPrecision(decimal amount)
    {
        // SQL Server decimal(18,2) allows 16 integer digits and two fractional digits.
        const decimal maxAmount = 9999999999999999.99m;
        return amount >= -maxAmount && amount <= maxAmount && decimal.Round(amount, 2) == amount;
    }

    private static bool HasDuplicateProperties(JsonElement value)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return value.EnumerateObject().Any(property => !names.Add(property.Name));
    }

    private static bool HasInexactAmounts(JsonElement rows, string field)
    {
        foreach (var row in rows.EnumerateArray())
        {
            foreach (var property in row.EnumerateObject())
            {
                if (!property.Name.Equals(field, StringComparison.OrdinalIgnoreCase) ||
                    property.Value.ValueKind != JsonValueKind.Number)
                    continue;

                // The decimal deserializer can round excess JSON digits before validation sees them.
                var number = property.Value.GetRawText().AsSpan();
                var exponentStart = number.IndexOfAny('e', 'E');
                var significand = exponentStart < 0 ? number : number[..exponentStart];
                if (significand.IndexOfAny("123456789") < 0)
                    continue;

                var exponent = 0;
                if (exponentStart >= 0 && !int.TryParse(number[(exponentStart + 1)..],
                        NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent))
                    return true;

                var point = significand.IndexOf('.');
                var fractionalDigits = point < 0 ? 0 : significand.Length - point - 1;
                var trailingZeros = 0;
                for (var index = significand.Length - 1; index >= 0; index--)
                {
                    if (significand[index] == '.')
                        continue;
                    if (significand[index] != '0')
                        break;
                    trailingZeros++;
                }

                if ((long)fractionalDigits - exponent - trailingZeros > 2)
                    return true;
            }
        }

        return false;
    }

    public static (BackupContents? Backup, string? Error) Validate(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object)
            return (null, "Invalid JSON object.");

        if (HasDuplicateProperties(data))
            return (null, "Duplicate JSON properties are not supported.");

        if (!data.TryGetProperty("sourceNamespace", out JsonElement sourceElement) ||
            sourceElement.ValueKind != JsonValueKind.String)
            return (null, "Missing source identifier. Please use a supported export file.");

        var sourceNamespace = sourceElement.GetString();

        if (sourceNamespace is null || !BackupSourceNamespace.IsSupportedLegacyNamespace(sourceNamespace))
            return (null, "Invalid source identifier.");

        if (!TryGetArray(data, "categories", out JsonElement categories) ||
            !TryGetArray(data, "transactions", out JsonElement transactions) ||
            !TryGetArray(data, "savingGoals", out JsonElement savingGoals) ||
            !TryGetArray(data, "budgets", out JsonElement budgets) ||
            !TryGetArray(data, "contributions", out JsonElement contributions))

            return (null, "Invalid import JSON structure.");

        if (categories.GetArrayLength() + transactions.GetArrayLength() + savingGoals.GetArrayLength() +
            budgets.GetArrayLength() + contributions.GetArrayLength() > BackupLimits.MaxRecords)
            return (null, $"A backup may contain at most {BackupLimits.MaxRecords} financial records.");

        // Case-insensitive legacy field names must still identify exactly one value.
        if (new[] { categories, transactions, savingGoals, budgets, contributions }
                .Any(array => array.EnumerateArray().Any(row =>
                    row.ValueKind == JsonValueKind.Object && HasDuplicateProperties(row))))
            return (null, "Duplicate JSON properties are not supported.");

        List<ImportCategory>? importCategories;
        List<ImportTransaction>? importTransactions;
        List<ImportSavingGoal>? importSavingGoals;
        List<ImportBudget>? importBudgets;
        List<ImportContribution>? importContributions;

        try
        {
            importCategories = categories.Deserialize<List<ImportCategory>>(ImportOptions);

            importTransactions = transactions.Deserialize<List<ImportTransaction>>(ImportOptions);

            importSavingGoals = savingGoals.Deserialize<List<ImportSavingGoal>>(ImportOptions);

            importBudgets = budgets.Deserialize<List<ImportBudget>>(ImportOptions);

            importContributions = contributions.Deserialize<List<ImportContribution>>(ImportOptions);
        }
        catch (JsonException)
        {
            return (null, "Invalid JSON data.");
        }

        if (importCategories == null ||
            importTransactions == null ||
            importSavingGoals == null ||
            importBudgets == null ||
            importContributions == null)

            return (null, "Invalid import data.");

        if (importCategories.Any(c => c == null || c.Id == null || c.Id <= 0 ||
            string.IsNullOrWhiteSpace(c.Name) || c.Name.Length > 450))
            return (null, "Invalid category data.");

        if (importTransactions.Any(t => t == null || t.Id == null || t.Id <= 0 ||
            string.IsNullOrWhiteSpace(t.Name) || t.Amount == null || t.Amount <= 0 || !FitsFinancialPrecision(t.Amount.Value) ||
            t.Date == null || t.CategoryId == null || t.CategoryId <= 0 || t.Type == null || !Enum.IsDefined(t.Type.Value)))

            return (null, "Invalid transaction data.");

        if (importSavingGoals.Any(g => g == null || g.Id == null || g.Id <= 0 || string.IsNullOrWhiteSpace(g.Name) || g.Name.Length > 450 ||
            g.TargetAmount == null || g.TargetAmount <= 0 || !FitsFinancialPrecision(g.TargetAmount.Value) ||
            g.SavedAmount == null || g.SavedAmount < 0 || !FitsFinancialPrecision(g.SavedAmount.Value)))

            return (null, "Invalid saving goals data.");

        if (importBudgets.Any(b => b == null || b.Id == null || b.Id <= 0 || b.CategoryId == null ||
            b.CategoryId <= 0 || b.MonthlyLimit == null || b.MonthlyLimit <= 0 ||
            !FitsFinancialPrecision(b.MonthlyLimit.Value) || b.Date == null))

            return (null, "Invalid budget data.");

        if (importContributions.Any(c => c == null || c.Id == null || c.Id <= 0 || c.SavingGoalId == null ||
            c.SavingGoalId <= 0 || c.Amount == null || c.Amount <= 0 ||
            !FitsFinancialPrecision(c.Amount.Value) || c.Date == null))

            return (null, "Invalid contributions data.");

        if (HasInexactAmounts(transactions, "amount") || HasInexactAmounts(budgets, "monthlyLimit") ||
            HasInexactAmounts(savingGoals, "targetAmount") || HasInexactAmounts(savingGoals, "savedAmount") ||
            HasInexactAmounts(contributions, "amount"))
            return (null, "Financial amounts must be exact to the cent.");

        // A legacy backup has dates but no timezone. Allow the latest valid local date.
        var utcNow = DateTime.UtcNow;
        var latestLocalDate = DateOnly.FromDateTime(utcNow.AddHours(14));
        var today = DateOnly.FromDateTime(utcNow);
        if (importTransactions.Any(row => row.Date > latestLocalDate) ||
            importContributions.Any(row => row.Date > latestLocalDate))
            return (null, "Transaction and contribution dates must not be in the future.");
        if (importBudgets.Any(row => row.Date < today.AddYears(-50) || row.Date > today.AddYears(50)))
            return (null, "Budget dates must be within 50 years of the current date.");
        if (importSavingGoals.Any(goal => goal.SavedAmount > goal.TargetAmount))
            return (null, "A saving goal balance exceeds its target.");

        if (importCategories.Select(c => c.Id).Distinct().Count() != importCategories.Count)
            return (null, "Duplicate category IDs.");

        if (importTransactions.Select(t => t.Id).Distinct().Count() != importTransactions.Count)
            return (null, "Duplicate transaction IDs.");

        if (importSavingGoals.Select(g => g.Id).Distinct().Count() != importSavingGoals.Count)
            return (null, "Duplicate saving goal IDs.");

        if (importBudgets.Select(b => b.Id).Distinct().Count() != importBudgets.Count)
            return (null, "Duplicate budget IDs.");

        if (importContributions.Select(c => c.Id).Distinct().Count() != importContributions.Count)
            return (null, "Duplicate contribution IDs.");

        if (importCategories.Select(c => c.Name!.TrimEnd(' ')).Distinct(StringComparer.OrdinalIgnoreCase)
            .Count() != importCategories.Count)
            return (null, "Duplicate category names.");

        if (importSavingGoals.Select(goal => goal.Name!.TrimEnd(' ')).Distinct(StringComparer.OrdinalIgnoreCase)
            .Count() != importSavingGoals.Count)
            return (null, "Duplicate saving goal names.");

        if (importBudgets.Any(budget => budget.Date!.Value.Day != 1))
            return (null, "Budget dates must be the first day of the month. No dates were changed.");

        if (importBudgets.Select(budget => (budget.CategoryId, budget.Date)).Distinct().Count() != importBudgets.Count)
            return (null, "Duplicate budgets for a category and month.");

        var categoryIds = importCategories.Select(c => c.Id).ToHashSet();

        var savingGoalIds = importSavingGoals.Select(g => g.Id).ToHashSet();

        if (importTransactions.Any(t => !categoryIds.Contains(t.CategoryId)))
            return (null, "Transaction references an unknown category.");

        if (importBudgets.Any(b => !categoryIds.Contains(b.CategoryId)))
            return (null, "Budget references an unknown category.");

        if (importContributions.Any(c => !savingGoalIds.Contains(c.SavingGoalId)))
            return (null, "Contribution references an unknown saving goal.");

        var contributionTotals = importContributions.GroupBy(row => row.SavingGoalId!.Value)
            .ToDictionary(group => group.Key, group => group.Sum(row => row.Amount!.Value));
        if (importSavingGoals.Any(goal => contributionTotals.GetValueOrDefault(goal.Id!.Value) > goal.SavedAmount))
            return (null, "A saving goal balance is smaller than its listed contributions.");

        return (new BackupContents(sourceNamespace, importCategories, importTransactions,
            importSavingGoals, importBudgets, importContributions), null);
    }
}
