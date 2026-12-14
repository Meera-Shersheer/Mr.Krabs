using System.Data;
using System.Text.Json;
using backend.Data;
using backend.Models;
using backend.Privacy;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public sealed class ExportService
{
    private const int MaxFileBytes = 4 * 1024 * 1024;
    private const int MaxRecords = 10_000;

    private readonly AppDbContext _context;

    public ExportService(AppDbContext context)
    {
        _context = context;
    }

    internal async Task<PrivacyResult> ExportAsync(ApplicationUser currentUser, int approvedWorkspaceId, bool useCsv)
    {
        try
        {
            // Read the workspace and all its records in one consistent snapshot.
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var result = await ReadExportDataAsync(currentUser.Id, approvedWorkspaceId, includeProfile: !useCsv);
            await transaction.CommitAsync();
            if (result.Value is not FinancialExportData data)
                return result;

            var fileBytes = useCsv ? FinancialExportCsv.Write(data) : JsonSerializer.SerializeToUtf8Bytes(data);
            if (fileBytes.Length > MaxFileBytes)
                return TooLarge();

            return PrivacyResult.Success(fileBytes);
        }
        catch (Exception error) when (
            error is Microsoft.Data.SqlClient.SqlException { Number: -2 } ||
            error.InnerException is Microsoft.Data.SqlClient.SqlException { Number: -2 } ||
            error.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
        {
            return PrivacyResult.Conflict("Financial export conflicted with another operation. Please retry.");
        }
    }

    private async Task<PrivacyResult> ReadExportDataAsync(string userId, int approvedWorkspaceId, bool includeProfile)
    {
        var ownedWorkspaceIds = await PersonalExportWorkspace.FindOwnedIdsAsync(_context, userId);
        if (ownedWorkspaceIds.Count == 0)
            return PrivacyResult.NotFound("Personal workspace not found.");
        if (ownedWorkspaceIds.Count > 1)
            return PrivacyResult.Conflict("Multiple personal workspaces found. Resolve workspace ownership before exporting.");

        var workspaceId = ownedWorkspaceIds[0];
        // The approval covers the workspace that the requester owned when they applied.
        if (workspaceId != approvedWorkspaceId)
            return PrivacyResult.Conflict("The personal workspace changed. Submit a new export request.");
        if (await PersonalExportWorkspace.HasOtherUsersDataAsync(_context, workspaceId, userId))
            return PrivacyResult.Conflict("Your personal workspace contains another user's membership or financial records.");

        // All exported record types share one row limit.
        var remainingRecordSlots = MaxRecords;
        async Task<List<T>?> ReadRecordsAsync<T>(IQueryable<T> query)
        {
            // Read one extra row to detect oversized exports without truncating them.
            var rows = await query.Take(remainingRecordSlots + 1).ToListAsync();
            if (rows.Count > remainingRecordSlots)
                return null;

            remainingRecordSlots -= rows.Count;
            return rows;
        }

        var transactionQuery = _context.Transactions.AsNoTracking()
            .Where(row => row.WorkspaceId == workspaceId && row.CreatedByUserId == userId);
        var goalQuery = _context.SavingGoals.AsNoTracking()
            .Where(row => row.WorkspaceId == workspaceId && row.CreatedByUserId == userId);

        var categoryQuery = _context.Categories.AsNoTracking()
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
            var account = _context.Users.AsNoTracking().Where(row => row.Id == userId);
            var profileBytes = await account
                .Select(row => (long?)EF.Functions.DataLength(row.FullName) +
                    (EF.Functions.DataLength(row.Email) ?? 0))
                .SingleOrDefaultAsync();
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

        var budgets = await ReadRecordsAsync(_context.Budgets.AsNoTracking()
            .Where(row => row.WorkspaceId == workspaceId && row.CreatedByUserId == userId)
            .OrderBy(row => row.Id)
            .Select(row => new ExportBudget(row.Id, row.CategoryId, row.MonthlyLimit, row.Date)));
        if (budgets is null)
            return TooManyRecords();

        var contributions = await ReadRecordsAsync(_context.SavingGoalContributions.AsNoTracking()
            .Where(row => row.SavingGoal.WorkspaceId == workspaceId && row.CreatedByUserId == userId)
            .OrderBy(row => row.Id)
            .Select(row => new ExportContribution(row.Id, row.SavingGoalId, row.Amount, row.Date)));
        if (contributions is null)
            return TooManyRecords();

        // A report should only reference categories in the approved workspace.
        var categoryIds = categories.Select(row => row.Id).ToHashSet();
        if (transactions.Any(row => !categoryIds.Contains(row.CategoryId)) ||
            budgets.Any(row => !categoryIds.Contains(row.CategoryId)))
            return PrivacyResult.Conflict("Your personal workspace contains records linked to categories outside this export scope.");

        return PrivacyResult.Success(new FinancialExportData(transactions, profile, categories, goals, budgets, contributions));
    }

    private static PrivacyResult TooManyRecords() =>
        PrivacyResult.Conflict($"A financial export can contain up to {MaxRecords:N0} records.");

    private static PrivacyResult TooLarge() => PrivacyResult.Conflict("A financial export can be up to 4 MiB.");
}
