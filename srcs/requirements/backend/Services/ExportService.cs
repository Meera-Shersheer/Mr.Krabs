using System.Data;
using System.Text.Json;
using backend.Data;
using backend.Models;
using backend.Privacy;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public sealed class ExportService(AppDbContext context)
{
    internal async Task<PrivacyResult> ExportAsync(ApplicationUser currentUser, int workspaceScope, bool csv)
    {
        try
        {
            // Serializable keeps related reads consistent without a database-wide setting change.
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var result = await ReadBackupAsync(currentUser, workspaceScope);
            await transaction.CommitAsync();
            if (result.Outcome != PrivacyOutcome.Success)
                return result;

            var bytes = JsonSerializer.SerializeToUtf8Bytes(result.Value);
            if (bytes.LongLength > BackupLimits.MaxRequestBytes)
                return PrivacyResult.Conflict("Your financial backup exceeds the 4 MiB restore limit. No backup was generated.");

            using var document = JsonDocument.Parse(bytes);
            var (backup, error) = BackupValidation.Validate(document.RootElement);
            return error is null
                ? PrivacyResult.Success(csv ? BackupCsv.Write(backup!) : bytes)
                : PrivacyResult.Conflict($"Your financial backup cannot be restored. {error}");
        }
        catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
        {
            return PrivacyResult.Conflict("Backup export conflicted with another operation. Please retry.");
        }
    }

    private async Task<PrivacyResult> ReadBackupAsync(ApplicationUser currentUser, int workspaceScope)
    {
        var workspaceIds = await PersonalBackupWorkspace.FindOwnedIdsAsync(context, currentUser.Id);
        if (workspaceIds.Count == 0)
            return PrivacyResult.NotFound("Personal workspace not found.");
        if (workspaceIds.Count > 1)
            return PrivacyResult.Conflict("Multiple personal workspaces found. Resolve workspace ownership before exporting.");

        var workspaceId = workspaceIds[0];
        if (workspaceId != workspaceScope)
            return PrivacyResult.Conflict("The personal workspace changed. Submit a new export request.");
        if (await PersonalBackupWorkspace.HasOtherUsersDataAsync(context, workspaceId, currentUser.Id))
            return PrivacyResult.Conflict("Your personal workspace contains another user's membership or financial records.");

        var userInfo = await context.Users.AsNoTracking()
            .Where(user => user.Id == currentUser.Id)
            .Select(user => new { user.Id, user.FullName, user.Email })
            .SingleOrDefaultAsync();
        if (userInfo is null)
            return PrivacyResult.NotFound("Account not found.");

        var remainingRecords = BackupLimits.MaxRecords;

        async Task<List<T>?> ReadRecordsAsync<T>(IQueryable<T> query)
        {
            // Read at most one record beyond the remaining allowance to detect overflow without truncating.
            var rows = await query.Take(remainingRecords + 1).ToListAsync();
            if (rows.Count > remainingRecords)
                return null;

            remainingRecords -= rows.Count;
            return rows;
        }

        static PrivacyResult TooManyRecords() =>
            PrivacyResult.Conflict($"Your financial backup exceeds the {BackupLimits.MaxRecords} record restore limit. No backup was generated.");

        var transactions = await ReadRecordsAsync(context.Transactions
            .AsNoTracking()
            .Where(t =>
                t.CreatedByUserId == currentUser.Id &&
                t.WorkspaceId == workspaceId)
            .OrderBy(row => row.Id)
            .Select(t => new
            {
                t.Id,
                t.Name,
                t.Amount,
                t.Date,
                t.Type,
                t.CategoryId,
                t.WorkspaceId
            }));
        if (transactions is null)
            return TooManyRecords();

        var categories = await ReadRecordsAsync(context.Categories
            .AsNoTracking()
            .Where(c =>
                c.CreatedByUserId == currentUser.Id &&
                c.WorkspaceId == workspaceId)
            .OrderBy(row => row.Id)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.WorkspaceId
            }));
        if (categories is null)
            return TooManyRecords();

        var savingGoals = await ReadRecordsAsync(context.SavingGoals
            .AsNoTracking()
            .Where(g =>
                g.CreatedByUserId == currentUser.Id &&
                g.WorkspaceId == workspaceId)
            .OrderBy(row => row.Id)
            .Select(g => new
            {
                g.Id,
                g.Name,
                g.SavedAmount,
                g.TargetAmount,
                g.WorkspaceId
            }));
        if (savingGoals is null)
            return TooManyRecords();

        var budgets = await ReadRecordsAsync(context.Budgets
            .AsNoTracking()
            .Where(b =>
                b.CreatedByUserId == currentUser.Id &&
                b.WorkspaceId == workspaceId)
            .OrderBy(row => row.Id)
            .Select(b => new
            {
                b.Id,
                b.CategoryId,
                b.MonthlyLimit,
                b.Date,
                b.WorkspaceId
            }));
        if (budgets is null)
            return TooManyRecords();

        var contributions = await ReadRecordsAsync(context.SavingGoalContributions
            .AsNoTracking()
            .Where(c =>
                c.CreatedByUserId == currentUser.Id &&
                c.SavingGoal.WorkspaceId == workspaceId)
            .OrderBy(row => row.Id)
            .Select(c => new
            {
                c.Id,
                c.SavingGoalId,
                c.Amount,
                c.Date
            }));
        if (contributions is null)
            return TooManyRecords();

        var exportData = new
        {
            sourceNamespace = $"{currentUser.Id}:{workspaceId}",
            transactions,
            userInfo,
            categories,
            savingGoals,
            budgets,
            contributions
        };

        return PrivacyResult.Success(exportData);
    }
}
