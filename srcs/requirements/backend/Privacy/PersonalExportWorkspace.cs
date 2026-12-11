using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Privacy;

internal static class PersonalExportWorkspace
{
    public static Task<List<int>> FindOwnedIdsAsync(AppDbContext context, string userId)
    {
        // Two results are enough to tell the caller ownership is ambiguous.
        return context.Workspaces
            .Where(workspace => workspace.Type == WorkspaceType.Personal &&
                workspace.Members.Any(member => member.UserId == userId && member.Role == WorkspaceRole.Owner))
            .Select(workspace => workspace.Id)
            .Take(2)
            .ToListAsync();
    }

    public static async Task<bool> HasOtherUsersDataAsync(AppDbContext context, int workspaceId, string userId)
    {
        // Membership and authorship are separate ways another user's data can be present.
        return await context.WorkspaceMembers.AnyAsync(member =>
                member.WorkspaceId == workspaceId && member.UserId != userId)
            || await context.Transactions.AnyAsync(transaction =>
                transaction.WorkspaceId == workspaceId && transaction.CreatedByUserId != userId)
            || await context.Categories.AnyAsync(category =>
                category.WorkspaceId == workspaceId && category.CreatedByUserId != userId)
            || await context.Budgets.AnyAsync(budget =>
                budget.WorkspaceId == workspaceId && budget.CreatedByUserId != userId)
            || await context.SavingGoals.AnyAsync(goal =>
                goal.WorkspaceId == workspaceId && goal.CreatedByUserId != userId)
            || await context.SavingGoalContributions.AnyAsync(contribution =>
                contribution.SavingGoal.WorkspaceId == workspaceId && contribution.CreatedByUserId != userId);
    }
}
