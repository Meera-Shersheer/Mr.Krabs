using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using backend.Data;
using backend.DTOs;
using backend.Models;
using backend.Privacy;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public sealed class ImportService(AppDbContext context, IConfiguration configuration)
{
    internal async Task<PrivacyResult> ImportAsync(ApplicationUser currentUser, string mode, JsonElement data, string? conflictMode = null)
    {
        if (mode != "merge" && mode != "replace")
            return PrivacyResult.Invalid("Invalid import mode. Use 'merge' or 'replace'.");

        var keepLocal = conflictMode == "keep-local";
        if (conflictMode is not null && (!keepLocal || mode != "merge"))
            return PrivacyResult.Invalid("The optional conflictMode=keep-local is supported only for Merge.");

        // Validate the backup before opening a transaction.
        var (backup, error) = BackupValidation.Validate(data);
        if (backup is null)
            return PrivacyResult.Invalid(error!);

        var (sourceNamespace, importCategories, importTransactions, importSavingGoals,
            importBudgets, importContributions) = backup;

        await using var dbTransaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

        try
        {
            var workspaceIds = await PersonalBackupWorkspace.FindOwnedIdsAsync(context, currentUser.Id);
            if (workspaceIds.Count == 0)
                return PrivacyResult.NotFound("Personal workspace not found.");
            if (workspaceIds.Count > 1)
                return PrivacyResult.Conflict("Multiple personal workspaces found. Resolve workspace ownership before importing.");

            var workspaceId = workspaceIds[0];
            if (await PersonalBackupWorkspace.HasOtherUsersDataAsync(context, workspaceId, currentUser.Id))
                return PrivacyResult.Conflict("Your personal workspace contains another user's membership or financial records.");

            // Merge must not duplicate the workspace that produced the backup.
            var ownSource = $"{currentUser.Id}:{workspaceId}";

            if (mode == "merge" && string.Equals(BackupSourceNamespace.Canonicalize(sourceNamespace),
                    BackupSourceNamespace.Canonicalize(ownSource), StringComparison.Ordinal))
                return PrivacyResult.Conflict("This backup belongs to your current workspace. " +
                    "Use Replace to restore it instead of Merge.");

            // Require the completed backfill and its original key before any import writes.
            var namespaceProtection = BackupSourceNamespace.FromConfiguration(
                configuration[BackupSourceNamespace.KeyConfiguration]);
            if (namespaceProtection is null)
                return PrivacyResult.Unavailable("Backup import is unavailable.");

            var migrations = await context.Database.GetAppliedMigrationsAsync();
            if (!migrations.Any(migration => migration.EndsWith("_EnforceProtectedBackupNamespaces", StringComparison.Ordinal)))
                return PrivacyResult.Unavailable("Backup import is unavailable.");

            var state = await context.BackupNamespaceStates.AsNoTracking()
                .SingleOrDefaultAsync(state => state.Id == BackupNamespaceState.SingletonId);
            if (state is null || !namespaceProtection.MatchesKey(state.KeyVerifier))
                return PrivacyResult.Unavailable("Backup import is unavailable.");

            var storedNamespace = namespaceProtection.Protect(sourceNamespace);

            if (mode == "replace")
            {
                // Protect categories that another workspace still uses.
                if (await PersonalBackupWorkspace.HasExternalCategoryReferencesAsync(context, workspaceId))
                    return PrivacyResult.Conflict("Other workspace records reference your personal categories. Resolve those relationships before replacing your data.");

                await DeletePersonalBackupRowsAsync(currentUser.Id, workspaceId);
                var importedCount = await RestoreBackupAsync(backup, currentUser.Id, workspaceId, storedNamespace);
                await dbTransaction.CommitAsync();
                return ImportCompleted(mode, importedCount, 0);
            }

            var existingMappings = await context.ImportedRecordMappings
                .Where(m => m.UserId == currentUser.Id &&
                    m.SourceNamespace == storedNamespace).ToListAsync();

            // An empty workspace can use the same batched insert path as Replace without deleting any mappings.
            if (existingMappings.Count == 0 &&
                !await context.Categories.AnyAsync(row => row.WorkspaceId == workspaceId) &&
                !await context.SavingGoals.AnyAsync(row => row.WorkspaceId == workspaceId) &&
                !await context.Transactions.AnyAsync(row => row.WorkspaceId == workspaceId) &&
                !await context.Budgets.AnyAsync(row => row.WorkspaceId == workspaceId))
            {
                var importedCount = await RestoreBackupAsync(backup, currentUser.Id, workspaceId, storedNamespace);
                await dbTransaction.CommitAsync();
                return ImportCompleted(mode, importedCount, 0);
            }

            // Resolve mapped records by type in bounded queries instead of one lookup per backup record.
            var mapped = context.ImportedRecordMappings.Where(row =>
                row.UserId == currentUser.Id && row.SourceNamespace == storedNamespace);
            var categoryIds = await context.Categories.Where(row => row.WorkspaceId == workspaceId &&
                row.CreatedByUserId == currentUser.Id &&
                mapped.Any(map => map.EntityType == "Category" && map.DestinationRecordId == row.Id))
                .Select(row => row.Id).ToHashSetAsync();
            var goalIds = await context.SavingGoals.Where(row => row.WorkspaceId == workspaceId &&
                row.CreatedByUserId == currentUser.Id &&
                mapped.Any(map => map.EntityType == "SavingGoal" && map.DestinationRecordId == row.Id))
                .ToDictionaryAsync(row => row.Id);
            var transactionIds = await context.Transactions.Where(row => row.WorkspaceId == workspaceId &&
                row.CreatedByUserId == currentUser.Id &&
                mapped.Any(map => map.EntityType == "Transaction" && map.DestinationRecordId == row.Id))
                .Select(row => row.Id).ToHashSetAsync();
            var budgetIds = await context.Budgets.Where(row => row.WorkspaceId == workspaceId &&
                row.CreatedByUserId == currentUser.Id &&
                mapped.Any(map => map.EntityType == "Budget" && map.DestinationRecordId == row.Id))
                .Select(row => row.Id).ToHashSetAsync();
            var contributionIds = await context.SavingGoalContributions.Where(row =>
                row.SavingGoal.WorkspaceId == workspaceId && row.CreatedByUserId == currentUser.Id &&
                mapped.Any(map => map.EntityType == "Contribution" && map.DestinationRecordId == row.Id))
                .Select(row => row.Id).ToHashSetAsync();

            var mappingLookup = existingMappings.ToDictionary(m => (m.EntityType, m.SourceRecordId));

            var contributionsByGoal = importContributions.ToLookup(item => item.SavingGoalId!.Value);

            var categoryIdMap = new Dictionary<int, int>();
            var goalIdMap = new Dictionary<int, int>();

            int imported = 0;
            int skipped = 0;
            // Skip mapped records or report a change in the source.
            int? FindExisting(string entityType, int sourceId, string hash)
            {
                if (!mappingLookup.TryGetValue((entityType, sourceId), out var mapping))
                    return null;

                if (mapping.ContentHash != hash && !keepLocal)
                    throw new ImportConflictException(
                        $"Previously imported {entityType} {sourceId} has changed. Merge keeps your current data. " +
                        "Review the source change, or use Replace only if you intend to overwrite the entire personal workspace.");

                skipped++;
                return mapping.DestinationRecordId;
            }

            void AddMapping(string entityType, int sourceId, int destinationId, string hash)
            {
                var mapping = new ImportedRecordMapping
                {
                    UserId = currentUser.Id,
                    SourceNamespace = storedNamespace,
                    EntityType = entityType,
                    SourceRecordId = sourceId,
                    DestinationRecordId = destinationId,
                    ContentHash = hash
                };

                context.ImportedRecordMappings.Add(mapping);

                mappingLookup[(entityType, sourceId)] = mapping;
            }

            var newCategories = new List<(ImportCategory Source, Category Destination, string Hash)>();
            foreach (var item in importCategories)
            {
                var sourceId = item.Id!.Value;
                var hash = GetHash(item);

                var existingId = FindExisting("Category", sourceId, hash);

                if (existingId.HasValue)
                {
                    if (!categoryIds.Contains(existingId.Value))
                        throw MissingDestination("category", sourceId);

                    categoryIdMap[sourceId] = existingId.Value;
                    continue;
                }

                var categoryName = item.Name!;

                var matchingCategories = await context.Categories
                    .Where(category => category.WorkspaceId == workspaceId &&
                        category.CreatedByUserId == currentUser.Id && category.Name == categoryName)
                    .Take(2)
                    .ToListAsync();
                if (matchingCategories.Count > 1)
                    throw new ImportConflictException("Multiple local categories match an incoming category. Resolve the duplicate names before importing.");

                var category = matchingCategories.SingleOrDefault();

                if (category == null)
                {
                    category = new Category
                    {
                        Name = categoryName,
                        WorkspaceId = workspaceId,
                        CreatedByUserId = currentUser.Id
                    };

                    context.Categories.Add(category);
                    newCategories.Add((item, category, hash));
                    imported++;
                }
                else
                {
                    skipped++;
                    categoryIdMap[sourceId] = category.Id;
                    AddMapping("Category", sourceId, category.Id, hash);
                }
            }

            if (categoryIdMap.Values.Distinct().Count() != categoryIdMap.Count)
                throw new ImportConflictException("Multiple backup categories match the same local category. Resolve the category names before importing.");

            await context.SaveChangesAsync();
            foreach (var (source, destination, hash) in newCategories)
            {
                var sourceId = source.Id!.Value;
                categoryIdMap[sourceId] = destination.Id;
                AddMapping("Category", sourceId, destination.Id, hash);
            }

            var newGoals = new List<(ImportSavingGoal Source, SavingGoal Destination, string Hash)>();
            foreach (var item in importSavingGoals)
            {
                var sourceId = item.Id!.Value;
                var hash = GetHash(item);

                if (mappingLookup.TryGetValue(("SavingGoal", sourceId), out var goalMapping))
                {
                    if (!goalIds.TryGetValue(goalMapping.DestinationRecordId, out var localGoal))
                        throw MissingDestination("saving goal", sourceId);

                    var sourceContributions = contributionsByGoal[sourceId];
                    var additions = sourceContributions
                        .Where(item => !mappingLookup.ContainsKey(("Contribution", item.Id!.Value)))
                        .ToArray();
                    if (additions.Length != 0)
                    {
                        var unchangedPriorContributions = sourceContributions.All(item => !mappingLookup.TryGetValue(("Contribution", item.Id!.Value), out var prior) ||
                                prior.ContentHash == GetHash(item));
                        ApplyGoalContributionDelta(item, localGoal, goalMapping, additions,
                            unchangedPriorContributions, hash);
                        imported++;
                    }
                    else
                    {
                        FindExisting("SavingGoal", sourceId, hash);
                    }

                    goalIdMap[sourceId] = localGoal.Id;
                    continue;
                }

                var goalName = item.Name!;
                if (await context.SavingGoals.AnyAsync(goal =>
                    goal.WorkspaceId == workspaceId && goal.Name == goalName))
                    throw new ImportConflictException("A different saving goal in this workspace already uses the incoming name. Review the source or use Replace only for a complete restore.");

                var goal = new SavingGoal
                {
                    Name = item.Name!,
                    TargetAmount = item.TargetAmount!.Value,
                    SavedAmount = item.SavedAmount!.Value,
                    WorkspaceId = workspaceId,
                    CreatedByUserId = currentUser.Id
                };

                context.SavingGoals.Add(goal);
                newGoals.Add((item, goal, hash));
                imported++;
            }

            await context.SaveChangesAsync();
            foreach (var (source, destination, hash) in newGoals)
            {
                var sourceId = source.Id!.Value;
                goalIdMap[sourceId] = destination.Id;
                AddMapping("SavingGoal", sourceId, destination.Id, hash);
            }

            var newTransactions = new List<(ImportTransaction Source, Transaction Destination, string Hash)>();
            foreach (var item in importTransactions)
            {
                var sourceId = item.Id!.Value;
                var hash = GetHash(item);

                var existingId = FindExisting("Transaction", sourceId, hash);

                if (existingId.HasValue)
                {
                    if (!transactionIds.Contains(existingId.Value))
                        throw MissingDestination("transaction", sourceId);

                    continue;
                }

                var transaction = new Transaction
                {
                    Name = item.Name!,
                    Amount = item.Amount!.Value,
                    Date = item.Date!.Value,
                    Type = item.Type!.Value,
                    CategoryId = categoryIdMap[item.CategoryId!.Value],
                    WorkspaceId = workspaceId,
                    CreatedByUserId = currentUser.Id
                };

                context.Transactions.Add(transaction);
                newTransactions.Add((item, transaction, hash));
                imported++;
            }
            await context.SaveChangesAsync();
            // Save mappings once the new transactions have local IDs.
            foreach (var (source, destination, hash) in newTransactions)
                AddMapping("Transaction", source.Id!.Value, destination.Id, hash);


            var newBudgets = new List<(ImportBudget Source, Budget Destination, string Hash)>();
            foreach (var item in importBudgets)
            {
                var sourceId = item.Id!.Value;
                var hash = GetHash(item);

                var existingId = FindExisting("Budget", sourceId, hash);

                if (existingId.HasValue)
                {
                    if (!budgetIds.Contains(existingId.Value))
                        throw MissingDestination("budget", sourceId);

                    continue;
                }

                var categoryId = categoryIdMap[item.CategoryId!.Value];
                if (await context.Budgets.AnyAsync(budget =>
                    budget.WorkspaceId == workspaceId && budget.CategoryId == categoryId &&
                    budget.Date == item.Date!.Value))
                    throw new ImportConflictException("A different budget already exists for the incoming category and month. Review the source or use Replace only for a complete restore.");

                var budget = new Budget
                {
                    CategoryId = categoryIdMap[item.CategoryId!.Value],
                    MonthlyLimit = item.MonthlyLimit!.Value,
                    Date = item.Date!.Value,
                    WorkspaceId = workspaceId,
                    CreatedByUserId = currentUser.Id
                };

                context.Budgets.Add(budget);
                newBudgets.Add((item, budget, hash));
                imported++;
            }

            await context.SaveChangesAsync();
            foreach (var (source, destination, hash) in newBudgets)
                AddMapping("Budget", source.Id!.Value, destination.Id, hash);

            var newContributions = new List<(ImportContribution Source, SavingGoalContribution Destination, string Hash)>();
            foreach (var item in importContributions)
            {
                var sourceId = item.Id!.Value;
                var hash = GetHash(item);

                var existingId = FindExisting("Contribution", sourceId, hash);

                if (existingId.HasValue)
                {
                    if (!contributionIds.Contains(existingId.Value))
                        throw MissingDestination("contribution", sourceId);

                    continue;
                }

                var contribution = new SavingGoalContribution
                {
                    SavingGoalId = goalIdMap[item.SavingGoalId!.Value],
                    CreatedByUserId = currentUser.Id,
                    Amount = item.Amount!.Value,
                    Date = item.Date!.Value
                };

                context.SavingGoalContributions.Add(contribution);
                newContributions.Add((item, contribution, hash));
                imported++;
            }
            await context.SaveChangesAsync();
            foreach (var (source, destination, hash) in newContributions)
                AddMapping("Contribution", source.Id!.Value, destination.Id, hash);

            await context.SaveChangesAsync();
            await dbTransaction.CommitAsync();

            return ImportCompleted(mode, imported, skipped);
        }
        // A conflict can happen after a batch has been saved. Roll it all back.
        catch (ImportConflictException ex)
        {
            await dbTransaction.RollbackAsync();
            return PrivacyResult.Conflict(ex.Message);
        }
        catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
        {
            // SQL Server has already rolled back the deadlock victim.
            return PrivacyResult.Conflict("Backup import conflicted with another operation. Please retry.");
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException
        { Number: 2601 or 2627 or 547 })
        {
            await dbTransaction.RollbackAsync();

            return PrivacyResult.Conflict("Import failed because of a database constraint. No changes were saved.");
        }
    }

    private async Task DeletePersonalBackupRowsAsync(string userId, int workspaceId)
    {
        // Remove dependent rows before their goals and categories.
        await context.SavingGoalContributions.Where(row =>
            row.CreatedByUserId == userId && row.SavingGoal.WorkspaceId == workspaceId).ExecuteDeleteAsync();
        await context.Budgets.Where(row =>
            row.CreatedByUserId == userId && row.WorkspaceId == workspaceId).ExecuteDeleteAsync();
        await context.Transactions.Where(row =>
            row.CreatedByUserId == userId && row.WorkspaceId == workspaceId).ExecuteDeleteAsync();
        await context.SavingGoals.Where(row =>
            row.CreatedByUserId == userId && row.WorkspaceId == workspaceId).ExecuteDeleteAsync();
        await context.Categories.Where(row =>
            row.CreatedByUserId == userId && row.WorkspaceId == workspaceId).ExecuteDeleteAsync();
        await context.ImportedRecordMappings.Where(row => row.UserId == userId).ExecuteDeleteAsync();
    }

    private async Task<int> RestoreBackupAsync(BackupContents backup, string userId, int workspaceId, string storedNamespace)
    {
        var categories = backup.Categories.ToDictionary(item => item.Id!.Value, item => new Category
        {
            Name = item.Name!, WorkspaceId = workspaceId, CreatedByUserId = userId
        });
        var goals = backup.SavingGoals.ToDictionary(item => item.Id!.Value, item => new SavingGoal
        {
            Name = item.Name!, TargetAmount = item.TargetAmount!.Value, SavedAmount = item.SavedAmount!.Value,
            WorkspaceId = workspaceId, CreatedByUserId = userId
        });
        var transactions = backup.Transactions.ToDictionary(item => item.Id!.Value, item => new Transaction
        {
            Name = item.Name!, Amount = item.Amount!.Value, Date = item.Date!.Value, Type = item.Type!.Value,
            Category = categories[item.CategoryId!.Value], WorkspaceId = workspaceId, CreatedByUserId = userId
        });
        var budgets = backup.Budgets.ToDictionary(item => item.Id!.Value, item => new Budget
        {
            Category = categories[item.CategoryId!.Value], MonthlyLimit = item.MonthlyLimit!.Value,
            Date = item.Date!.Value, WorkspaceId = workspaceId, CreatedByUserId = userId
        });
        var contributions = backup.Contributions.ToDictionary(item => item.Id!.Value, item => new SavingGoalContribution
        {
            SavingGoal = goals[item.SavingGoalId!.Value], Amount = item.Amount!.Value,
            Date = item.Date!.Value, CreatedByUserId = userId
        });

        // EF orders inserts by relationship and assigns IDs in provider-managed batches.
        context.Categories.AddRange(categories.Values);
        context.SavingGoals.AddRange(goals.Values);
        context.Transactions.AddRange(transactions.Values);
        context.Budgets.AddRange(budgets.Values);
        context.SavingGoalContributions.AddRange(contributions.Values);
        await context.SaveChangesAsync();

        ImportedRecordMapping Map<T>(string type, int id, int destinationId, T source) => new()
        {
            UserId = userId, SourceNamespace = storedNamespace, EntityType = type,
            SourceRecordId = id, DestinationRecordId = destinationId, ContentHash = GetHash(source)
        };
        var mappings = backup.Categories.Select(item => Map("Category", item.Id!.Value, categories[item.Id.Value].Id, item))
            .Concat(backup.SavingGoals.Select(item => Map("SavingGoal", item.Id!.Value, goals[item.Id.Value].Id, item)))
            .Concat(backup.Transactions.Select(item => Map("Transaction", item.Id!.Value, transactions[item.Id.Value].Id, item)))
            .Concat(backup.Budgets.Select(item => Map("Budget", item.Id!.Value, budgets[item.Id.Value].Id, item)))
            .Concat(backup.Contributions.Select(item => Map("Contribution", item.Id!.Value, contributions[item.Id.Value].Id, item)))
            .ToList();
        context.ImportedRecordMappings.AddRange(mappings);
        await context.SaveChangesAsync();
        return mappings.Count;
    }

    private static void ApplyGoalContributionDelta(ImportSavingGoal incoming, SavingGoal localGoal,
        ImportedRecordMapping mapping, IReadOnlyCollection<ImportContribution> additions,
        bool unchangedPriorContributions, string incomingHash)
    {
        var delta = additions.Sum(item => item.Amount!.Value);
        var previousBalance = incoming.SavedAmount!.Value - delta;
        var resultingBalance = localGoal.SavedAmount + delta;

        // The persisted hash proves that the source changed only by the new contribution amounts.
        // Accept the original decimal scale or the normal integral, cent, and SQL decimal forms.
        var scale = (decimal.GetBits(incoming.SavedAmount.Value)[3] >> 16) & 0xff;
        var matchesPriorSource = previousBalance >= 0 && new[] { scale, 0, 1, 2 }.Distinct().Any(places =>
        {
            var formatted = previousBalance.ToString($"F{places}", CultureInfo.InvariantCulture);
            var candidate = decimal.Parse(formatted, CultureInfo.InvariantCulture);
            return candidate == previousBalance && mapping.ContentHash == GetHash(new ImportSavingGoal
            {
                Id = incoming.Id, Name = incoming.Name, TargetAmount = incoming.TargetAmount, SavedAmount = candidate
            });
        });
        if (!unchangedPriorContributions || !matchesPriorSource ||
            incoming.SavedAmount > incoming.TargetAmount || resultingBalance < 0 || resultingBalance > localGoal.TargetAmount)
            throw new ImportConflictException($"Saving goal {incoming.Id} cannot safely reconcile its new contributions. " +
                "Review the source changes and local target before retrying Merge.");

        // Keep the local name, target and any independently recorded balance. Apply the verified delta once.
        localGoal.SavedAmount = resultingBalance;
        mapping.ContentHash = incomingHash;
    }

    private static PrivacyResult ImportCompleted(string mode, int imported, int skipped) =>
        PrivacyResult.Success(new { message = "Import completed successfully.", mode, imported, skipped });

    private static string GetHash<T>(T record)
    {
        var json = JsonSerializer.Serialize(record);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private static ImportConflictException MissingDestination(string entityName, int sourceId) =>
        new($"Mapped {entityName} {sourceId} no longer exists. Merge will not restore a deleted record. " +
            "Use another backup if appropriate, or use Replace only to restore the entire personal workspace.");

    private sealed class ImportConflictException(string message) : Exception(message);
}
