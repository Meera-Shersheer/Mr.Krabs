using System.Data;
using Microsoft.AspNetCore.Identity;
using backend.Data;
using backend.Models;
using backend.Privacy;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public sealed class AccountDeletionService
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public AccountDeletionService(AppDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    internal async Task<PrivacyResult> DeleteAsync(ApplicationUser currentUser, Guid requestId)
    {
        var userId = currentUser.Id;
        await using var deletionTransaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable);
        try
        {
            // Claim the approval in this transaction so a failed deletion restores it.
            var now = DateTime.UtcNow;
            var claimedApprovals = await _context.ExportRequests
                .Where(request => request.Id == requestId &&
                    request.UserId == userId &&
                    request.Purpose == ExportRequest.DeletionPurpose &&
                    request.Format == ExportRequest.DeletionFormat &&
                    request.Status == "approved" &&
                    request.ExpiresAt > now)
                .ExecuteUpdateAsync(update => update.SetProperty(request => request.Status, "deleting"));
            if (claimedApprovals == 0)
                return PrivacyResult.Forbidden("An active approval for your account deletion is required.");

            var ownsOrganization = await _context.WorkspaceMembers.AnyAsync(member =>
                member.UserId == userId &&
                member.Role == WorkspaceRole.Owner &&
                member.Workspace.Type == WorkspaceType.Organization);
            if (ownsOrganization)
                return PrivacyResult.Conflict("Transfer organization ownership before deleting your account.");

            var personalWorkspaceIds = await _context.Workspaces
                .Where(workspace => workspace.Type == WorkspaceType.Personal &&
                    workspace.Members.Any(member => member.UserId == userId && member.Role == WorkspaceRole.Owner))
                .Select(workspace => workspace.Id)
                .ToListAsync();

            // Check for other users' rows before removing an owned workspace.
            var hasOtherMembers = await _context.WorkspaceMembers
                .AnyAsync(member =>
                    personalWorkspaceIds.Contains(member.WorkspaceId) &&
                    member.UserId != userId);

            var hasOtherTransactions = await _context.Transactions
                .AnyAsync(transaction =>
                    personalWorkspaceIds.Contains(transaction.WorkspaceId) &&
                    transaction.CreatedByUserId != userId);

            var hasOtherCategories = await _context.Categories
                .AnyAsync(category =>
                    personalWorkspaceIds.Contains(category.WorkspaceId) &&
                    category.CreatedByUserId != userId);

            var hasOtherBudgets = await _context.Budgets
                .AnyAsync(budget =>
                    personalWorkspaceIds.Contains(budget.WorkspaceId) &&
                    budget.CreatedByUserId != userId);

            var hasOtherGoals = await _context.SavingGoals
                .AnyAsync(goal =>
                    personalWorkspaceIds.Contains(goal.WorkspaceId) &&
                    goal.CreatedByUserId != userId);

            var hasOtherContributions = await _context.SavingGoalContributions
                .AnyAsync(contribution =>
                    personalWorkspaceIds.Contains(contribution.SavingGoal.WorkspaceId) &&
                    contribution.CreatedByUserId != userId);

            if (hasOtherMembers || hasOtherTransactions || hasOtherCategories ||
                hasOtherBudgets || hasOtherGoals || hasOtherContributions)
                return PrivacyResult.Conflict("Other users depend on your personal workspace data. Contact support to review the personal workspace memberships and financial relationships.");

            var sharedRecordTypes = await FindSharedFinancialRecordsAsync(userId, personalWorkspaceIds);
            if (sharedRecordTypes.Count != 0)
                return PrivacyResult.Conflict(
                    $"Your account is required by shared financial records ({string.Join(", ", sharedRecordTypes)}). " +
                    "Contact the workspace owner or support to review these dependencies. Leaving the workspace does not remove them.");

            var otherWorkspacesUseTheseCategories = await _context.Transactions.AnyAsync(transaction =>
                personalWorkspaceIds.Contains(transaction.Category.WorkspaceId) &&
                !personalWorkspaceIds.Contains(transaction.WorkspaceId)) ||
                await _context.Budgets.AnyAsync(budget =>
                    budget.Category != null &&
                    personalWorkspaceIds.Contains(budget.Category.WorkspaceId) &&
                    !personalWorkspaceIds.Contains(budget.WorkspaceId));

            if (otherWorkspacesUseTheseCategories)
                return PrivacyResult.Conflict("Other workspace records depend on your categories. Ask the workspace owner to review the affected category links before deleting your account.");

            // Deleting the actor could break notices that belong to another user.
            if (await _context.Notifications.AnyAsync(notification =>
                notification.ActorUserId == userId && notification.RecipientUserId != userId))
            {
                return PrivacyResult.Conflict(
                    "Your account is referenced in another user's notifications. Contact support to review their retention before deleting your account.");
            }

            await _context.Notifications.Where(notification => notification.RecipientUserId == userId)
                .ExecuteDeleteAsync();

            await DeletePersonalFinancialRecordsAsync(personalWorkspaceIds);

            var email = currentUser.Email;
            await _context.WorkspaceInvitations
                .Where(invitation => invitation.InviterUserId == userId ||
                    (email != null && invitation.InviteeEmail.ToUpper() == email.ToUpper()))
                .ExecuteDeleteAsync();

            await _context.WorkspaceMembers.Where(member => member.UserId == userId).ExecuteDeleteAsync();

            await _context.Workspaces.Where(workspace => personalWorkspaceIds.Contains(workspace.Id)).ExecuteDeleteAsync();

            // Delete the Identity account last, after its required workspace links are gone.
            var identityResult = await _userManager.DeleteAsync(currentUser);
            if (!identityResult.Succeeded)
            {
                await deletionTransaction.RollbackAsync();
                return PrivacyResult.Conflict("Account deletion failed. No changes were saved.");
            }
            await deletionTransaction.CommitAsync();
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

    private async Task<List<string>> FindSharedFinancialRecordsAsync(string userId, List<int> personalWorkspaceIds)
    {
        // Required authorship links keep these records attached to the account.
        var hasSharedTransactions = await _context.Transactions
            .AnyAsync(transaction =>
                transaction.CreatedByUserId == userId &&
                !personalWorkspaceIds.Contains(transaction.WorkspaceId));

        var hasSharedCategories = await _context.Categories
            .AnyAsync(category =>
                category.CreatedByUserId == userId &&
                !personalWorkspaceIds.Contains(category.WorkspaceId));

        var hasSharedBudgets = await _context.Budgets
            .AnyAsync(budget =>
                budget.CreatedByUserId == userId &&
                !personalWorkspaceIds.Contains(budget.WorkspaceId));

        var hasSharedGoals = await _context.SavingGoals
            .AnyAsync(goal =>
                goal.CreatedByUserId == userId &&
                !personalWorkspaceIds.Contains(goal.WorkspaceId));

        var hasSharedContributions = await _context.SavingGoalContributions
            .AnyAsync(contribution =>
                contribution.CreatedByUserId == userId &&
                !personalWorkspaceIds.Contains(contribution.SavingGoal.WorkspaceId));

        var sharedRecordTypes = new List<string>();
        if (hasSharedTransactions)
            sharedRecordTypes.Add("transactions");
        if (hasSharedCategories)
            sharedRecordTypes.Add("categories");
        if (hasSharedBudgets)
            sharedRecordTypes.Add("budgets");
        if (hasSharedGoals)
            sharedRecordTypes.Add("saving goals");
        if (hasSharedContributions)
            sharedRecordTypes.Add("contributions");
        return sharedRecordTypes;
    }

    private async Task DeletePersonalFinancialRecordsAsync(List<int> personalWorkspaceIds)
    {
        // Remove dependent financial rows before their goals and categories.
        await _context.SavingGoalContributions.Where(contribution => personalWorkspaceIds.Contains(contribution.SavingGoal.WorkspaceId))
            .ExecuteDeleteAsync();

        await _context.Budgets.Where(budget => personalWorkspaceIds.Contains(budget.WorkspaceId))
            .ExecuteDeleteAsync();

        await _context.Transactions.Where(transaction => personalWorkspaceIds.Contains(transaction.WorkspaceId))
            .ExecuteDeleteAsync();

        await _context.SavingGoals.Where(goal => personalWorkspaceIds.Contains(goal.WorkspaceId))
            .ExecuteDeleteAsync();

        await _context.Categories.Where(category => personalWorkspaceIds.Contains(category.WorkspaceId))
            .ExecuteDeleteAsync();
    }
}
