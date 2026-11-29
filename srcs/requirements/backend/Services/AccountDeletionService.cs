using Microsoft.AspNetCore.Identity;
using backend.Data;
using backend.Models;
using backend.Privacy;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public sealed class AccountDeletionService(AppDbContext context, UserManager<ApplicationUser> userManager)
{
    internal async Task<PrivacyResult> DeleteAsync(ApplicationUser currentUser, Guid requestId)
    {
        var userId = currentUser.Id;
        await using var dbTransaction = await context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);
        try
        {
            // Claim the approval in the same transaction as the deletion. Any failure restores it.
            var now = DateTime.UtcNow;
            var claimed = await context.ExportRequests.Where(request => request.Id == requestId && request.UserId == userId &&
                    request.Purpose == ExportRequest.DeletionPurpose && request.Format == ExportRequest.DeletionFormat &&
                    request.Status == "approved" && request.ExpiresAt > now)
                .ExecuteUpdateAsync(update => update.SetProperty(request => request.Status, "deleting"));
            if (claimed == 0)
                return PrivacyResult.Forbidden("An active approval for your account deletion is required.");

            var ownsOrganization = await context.WorkspaceMembers
                .AnyAsync(m => m.UserId == userId && m.Role == WorkspaceRole.Owner &&
                    m.Workspace.Type == WorkspaceType.Organization);

            if (ownsOrganization)
                return PrivacyResult.Conflict("Transfer organization ownership before deleting your account.");

            var personalWorkspaceIds = await context.Workspaces
                .Where(w => w.Type == WorkspaceType.Personal && w.Members.Any(m =>
                        m.UserId == userId && m.Role == WorkspaceRole.Owner)).Select(w => w.Id).ToListAsync();

            var hasOtherMembers = await context.WorkspaceMembers
                .AnyAsync(m => personalWorkspaceIds.Contains(m.WorkspaceId) && m.UserId != userId);

            var hasOtherTransactions = await context.Transactions
                .AnyAsync(t => personalWorkspaceIds.Contains(t.WorkspaceId) && t.CreatedByUserId != userId);

            var hasOtherCategories = await context.Categories
                .AnyAsync(c => personalWorkspaceIds.Contains(c.WorkspaceId) && c.CreatedByUserId != userId);

            var hasOtherBudgets = await context.Budgets
                .AnyAsync(b => personalWorkspaceIds.Contains(b.WorkspaceId) && b.CreatedByUserId != userId);

            var hasOtherGoals = await context.SavingGoals
                .AnyAsync(g => personalWorkspaceIds.Contains(g.WorkspaceId) && g.CreatedByUserId != userId);

            var hasOtherContributions = await context.SavingGoalContributions
                    .AnyAsync(c => personalWorkspaceIds.Contains(c.SavingGoal.WorkspaceId) && c.CreatedByUserId != userId);

            if (hasOtherMembers || hasOtherTransactions || hasOtherCategories ||
                hasOtherBudgets || hasOtherGoals || hasOtherContributions)
                return PrivacyResult.Conflict("Other users depend on your personal workspace data. Contact support to review the personal workspace memberships and financial relationships.");

            var hasSharedTransactions = await context.Transactions
                .AnyAsync(t => t.CreatedByUserId == userId && !personalWorkspaceIds.Contains(t.WorkspaceId));

            var hasSharedCategories = await context.Categories
                .AnyAsync(c => c.CreatedByUserId == userId && !personalWorkspaceIds.Contains(c.WorkspaceId));

            var hasSharedBudgets = await context.Budgets
                .AnyAsync(b => b.CreatedByUserId == userId && !personalWorkspaceIds.Contains(b.WorkspaceId));

            var hasSharedGoals = await context.SavingGoals
                .AnyAsync(g => g.CreatedByUserId == userId && !personalWorkspaceIds.Contains(g.WorkspaceId));

            var hasSharedContributions = await context.SavingGoalContributions
                    .AnyAsync(c => c.CreatedByUserId == userId && !personalWorkspaceIds.Contains(c.SavingGoal.WorkspaceId));

            var sharedRecordTypes = new List<string>();
            if (hasSharedTransactions) sharedRecordTypes.Add("transactions");
            if (hasSharedCategories) sharedRecordTypes.Add("categories");
            if (hasSharedBudgets) sharedRecordTypes.Add("budgets");
            if (hasSharedGoals) sharedRecordTypes.Add("saving goals");
            if (hasSharedContributions) sharedRecordTypes.Add("contributions");

            if (sharedRecordTypes.Count != 0)
                return PrivacyResult.Conflict(
                    $"Your account is required by shared financial records ({string.Join(", ", sharedRecordTypes)}). " +
                    "Contact the workspace owner or support to review these dependencies. Leaving the workspace does not remove them.");

            var externalCategoryDependencies = await context.Transactions.AnyAsync(t =>
                personalWorkspaceIds.Contains(t.Category.WorkspaceId) && !personalWorkspaceIds.Contains(t.WorkspaceId))
                || await context.Budgets.AnyAsync(b => b.Category != null &&
                personalWorkspaceIds.Contains(b.Category.WorkspaceId) &&
                    !personalWorkspaceIds.Contains(b.WorkspaceId));

            if (externalCategoryDependencies)
                return PrivacyResult.Conflict("Other workspace records depend on your categories. Ask the workspace owner to review the affected category links before deleting your account.");

            if (await context.Notifications.AnyAsync(notification =>
                notification.ActorUserId == userId && notification.RecipientUserId != userId))
            {
                return PrivacyResult.Conflict(
                    "Your account is referenced in another user's notifications. Contact support to review their retention before deleting your account.");
            }

            await context.Notifications.Where(notification => notification.RecipientUserId == userId)
                .ExecuteDeleteAsync();

            // Remove dependent financial rows before their goals and categories.
            await context.SavingGoalContributions.Where(c => personalWorkspaceIds.Contains(c.SavingGoal.WorkspaceId))
                .ExecuteDeleteAsync();

            await context.Budgets.Where(b => personalWorkspaceIds.Contains(b.WorkspaceId))
                .ExecuteDeleteAsync();

            await context.Transactions.Where(t => personalWorkspaceIds.Contains(t.WorkspaceId))
                .ExecuteDeleteAsync();

            await context.SavingGoals.Where(g => personalWorkspaceIds.Contains(g.WorkspaceId))
                .ExecuteDeleteAsync();

            await context.Categories.Where(c => personalWorkspaceIds.Contains(c.WorkspaceId))
                .ExecuteDeleteAsync();

            var email = currentUser.Email;

            await context.WorkspaceInvitations.Where(i => i.InviterUserId == userId ||
                    (email != null && i.InviteeEmail.ToUpper() == email.ToUpper())).ExecuteDeleteAsync();

            await context.WorkspaceMembers.Where(m => m.UserId == userId).ExecuteDeleteAsync();

            await context.Workspaces.Where(w => personalWorkspaceIds.Contains(w.Id)).ExecuteDeleteAsync();

            var result = await userManager.DeleteAsync(currentUser);
            if (!result.Succeeded)
            {
                await dbTransaction.RollbackAsync();

                return PrivacyResult.Conflict("Account deletion failed. No changes were saved.");
            }
            await dbTransaction.CommitAsync();
            return PrivacyResult.Success(new
            {
                message = "Your account and personal data have been deleted."
            });
        }
        catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
        {
            // SQL Server already rolls back the transaction it selects as the deadlock victim.
            return PrivacyResult.Conflict("Account deletion conflicted with another operation. Please retry.");
        }
    }
}
