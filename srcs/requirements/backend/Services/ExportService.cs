using System.Data;
using System.Text.Json;
using backend.Data;
using backend.Models;
using backend.Privacy;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public sealed class ExportService(AppDbContext context)
{
    private const int MaxFileBytes = 4 * 1024 * 1024;
    private const int MaxRecords = 10_000;

    internal async Task<PrivacyResult> ExportAsync(ApplicationUser currentUser, int workspaceScope, bool csv)
    {
        try
        {
            // Read the workspace and all its records in one consistent snapshot.
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var result = await ReadExportAsync(currentUser.Id, workspaceScope, includeProfile: !csv);
            await transaction.CommitAsync();
            if (result.Value is not FinancialExportData data)
                return result;

            var bytes = csv ? FinancialExportCsv.Write(data) : JsonSerializer.SerializeToUtf8Bytes(data);
            return bytes.Length > MaxFileBytes ? TooLarge() : PrivacyResult.Success(bytes);
        }
        catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
        {
            return PrivacyResult.Conflict("Financial export conflicted with another operation. Please retry.");
        }
    }

    private async Task<PrivacyResult> ReadExportAsync(string userId, int workspaceScope, bool includeProfile)
    {
        var workspaceIds = await PersonalExportWorkspace.FindOwnedIdsAsync(context, userId);
        if (workspaceIds.Count == 0)
            return PrivacyResult.NotFound("Personal workspace not found.");
        if (workspaceIds.Count > 1)
            return PrivacyResult.Conflict("Multiple personal workspaces found. Resolve workspace ownership before exporting.");

        var workspaceId = workspaceIds[0];
        if (workspaceId != workspaceScope)
            return PrivacyResult.Conflict("The personal workspace changed. Submit a new export request.");
        if (await PersonalExportWorkspace.HasOtherUsersDataAsync(context, workspaceId, userId))
            return PrivacyResult.Conflict("Your personal workspace contains another user's membership or financial records.");

        var remainingRecords = MaxRecords;
        async Task<List<T>?> ReadRecordsAsync<T>(IQueryable<T> query)
        {
            // Read one extra row to detect oversized exports without truncating them.
            var rows = await query.Take(remainingRecords + 1).ToListAsync();
            if (rows.Count > remainingRecords)
                return null;

            remainingRecords -= rows.Count;
            return rows;
        }

        var transactionQuery = context.Transactions.AsNoTracking()
            .Where(row => row.WorkspaceId == workspaceId && row.CreatedByUserId == userId);
        var goalQuery = context.SavingGoals.AsNoTracking()
            .Where(row => row.WorkspaceId == workspaceId && row.CreatedByUserId == userId);

        var categoryQuery = context.Categories.AsNoTracking()
            .Where(row => row.WorkspaceId == workspaceId && row.CreatedByUserId == userId);

        // Reject oversized text before loading it into memory. The output check handles encoding and escaping.
        var nameBytes = await transactionQuery.SumAsync(row => (long?)EF.Functions.DataLength(row.Name)) ?? 0;
        nameBytes += await goalQuery.SumAsync(row => (long?)EF.Functions.DataLength(row.Name)) ?? 0;
        nameBytes += await categoryQuery.SumAsync(row => (long?)EF.Functions.DataLength(row.Name)) ?? 0;
        var maxTextBytes = 2L * MaxFileBytes;
        if (nameBytes > maxTextBytes)
            return TooLarge();

        ExportUser? profile = null;
        if (includeProfile)
        {
            // JSON includes profile text. Check its size in SQL before loading it.
            var account = context.Users.AsNoTracking().Where(row => row.Id == userId);
            var profileBytes = await account.Select(row => (long?)EF.Functions.DataLength(row.FullName)
                + (EF.Functions.DataLength(row.Email) ?? 0)).SingleOrDefaultAsync();
            if (profileBytes is null)
                return PrivacyResult.NotFound("Account not found.");
            if (profileBytes > maxTextBytes - nameBytes)
                return TooLarge();

            profile = await account.Select(row => new ExportUser(row.FullName, row.Email)).SingleAsync();
        }

        var transactions = await ReadRecordsAsync(transactionQuery.OrderBy(row => row.Id)
            .Select(row => new ExportTransaction(row.Id, row.Name, row.Amount, row.Date, row.Type, row.CategoryId)));
        if (transactions is null)
            return TooManyRecords();

        var categories = await ReadRecordsAsync(categoryQuery.OrderBy(row => row.Id)
            .Select(row => new ExportCategory(row.Id, row.Name)));
        if (categories is null)
            return TooManyRecords();

        var goals = await ReadRecordsAsync(goalQuery.OrderBy(row => row.Id)
            .Select(row => new ExportSavingGoal(row.Id, row.Name, row.SavedAmount, row.TargetAmount)));
        if (goals is null)
            return TooManyRecords();

        var budgets = await ReadRecordsAsync(context.Budgets.AsNoTracking()
            .Where(row => row.WorkspaceId == workspaceId && row.CreatedByUserId == userId)
            .OrderBy(row => row.Id).Select(row => new ExportBudget(row.Id, row.CategoryId, row.MonthlyLimit, row.Date)));
        if (budgets is null)
            return TooManyRecords();

        var contributions = await ReadRecordsAsync(context.SavingGoalContributions.AsNoTracking()
            .Where(row => row.SavingGoal.WorkspaceId == workspaceId && row.CreatedByUserId == userId)
            .OrderBy(row => row.Id).Select(row => new ExportContribution(row.Id, row.SavingGoalId, row.Amount, row.Date)));
        if (contributions is null)
            return TooManyRecords();

        // A report should only reference categories in the approved workspace.
        var categoryIds = categories.Select(row => row.Id).ToHashSet();
        if (transactions.Any(row => !categoryIds.Contains(row.CategoryId)) || budgets.Any(row => !categoryIds.Contains(row.CategoryId)))
            return PrivacyResult.Conflict("Your personal workspace contains records linked to categories outside this export scope.");

        return PrivacyResult.Success(new FinancialExportData(transactions, profile, categories, goals, budgets, contributions));
    }

    private static PrivacyResult TooManyRecords() =>
        PrivacyResult.Conflict($"A financial export can contain up to {MaxRecords:N0} records.");

    private static PrivacyResult TooLarge() => PrivacyResult.Conflict("A financial export can be up to 4 MiB.");
}
