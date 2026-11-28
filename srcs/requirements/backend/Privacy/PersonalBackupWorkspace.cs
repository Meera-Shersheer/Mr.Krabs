using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Privacy;

internal static class PersonalBackupWorkspace
{
    public static Task<List<int>> FindOwnedIdsAsync(AppDbContext context, string userId) =>
        context.Workspaces
            .Where(workspace => workspace.Type == WorkspaceType.Personal &&
                workspace.Members.Any(member => member.UserId == userId && member.Role == WorkspaceRole.Owner))
            .Select(workspace => workspace.Id)
            .Take(2)
            .ToListAsync();

    public static async Task<bool> HasOtherUsersDataAsync(AppDbContext context, int workspaceId, string userId) =>
        await context.WorkspaceMembers.AnyAsync(row => row.WorkspaceId == workspaceId && row.UserId != userId) ||
        await context.Transactions.AnyAsync(row => row.WorkspaceId == workspaceId && row.CreatedByUserId != userId) ||
        await context.Categories.AnyAsync(row => row.WorkspaceId == workspaceId && row.CreatedByUserId != userId) ||
        await context.Budgets.AnyAsync(row => row.WorkspaceId == workspaceId && row.CreatedByUserId != userId) ||
        await context.SavingGoals.AnyAsync(row => row.WorkspaceId == workspaceId && row.CreatedByUserId != userId) ||
        await context.SavingGoalContributions.AnyAsync(row =>
            row.SavingGoal.WorkspaceId == workspaceId && row.CreatedByUserId != userId);

    public static async Task<bool> HasExternalCategoryReferencesAsync(AppDbContext context, int workspaceId) =>
        await context.Transactions.AnyAsync(row =>
            row.WorkspaceId != workspaceId && row.Category.WorkspaceId == workspaceId) ||
        await context.Budgets.AnyAsync(row =>
            row.WorkspaceId != workspaceId && row.Category != null && row.Category.WorkspaceId == workspaceId);
}
