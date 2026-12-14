using System.Data;
using Microsoft.AspNetCore.Identity;
using backend.Data;
using backend.Hubs;
using Microsoft.AspNetCore.SignalR;
using backend.Models;
using backend.Privacy;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public sealed class AccountDeletionService
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    private readonly ConnectionTracker _tracker;
    private readonly IHubContext<FinancialTrackerHub> _hub;
    private readonly ILogger<AccountDeletionService> _logger;
    private readonly AutomaticWorkspaceOwnership _automaticOwnership;

    public AccountDeletionService(AppDbContext context, UserManager<ApplicationUser> userManager,
        ConnectionTracker tracker, IHubContext<FinancialTrackerHub> hub, ILogger<AccountDeletionService> logger,
        AutomaticWorkspaceOwnership automaticOwnership)
    {
        _context = context;
        _userManager = userManager;
        _tracker = tracker;
        _hub = hub;
        _logger = logger;
        _automaticOwnership = automaticOwnership;
    }

    internal async Task<PrivacyResult> DeleteAsync(ApplicationUser currentUser, Guid requestId)
        => await DeleteAsync(currentUser, requestId, adminActorId: null, isAdminDelete: false);

    internal async Task<PrivacyResult> DeleteByAdminAsync(ApplicationUser targetUser, string adminActorId)
        => await DeleteAsync(targetUser, Guid.Empty, adminActorId, isAdminDelete: true);

    private async Task<PrivacyResult> DeleteAsync(
        ApplicationUser currentUser, Guid requestId, string? adminActorId, bool isAdminDelete)
    {
        var userId = currentUser.Id;
        List<int> workspaceIds;
        List<AutomaticWorkspaceOwnership.Transfer> transfers;
        try
        {
            await using var deletionTransaction = await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);
            if (isAdminDelete)
            {
                if (userId == adminActorId)
                    return PrivacyResult.Forbidden("Administrators cannot delete their own account.");

                var activeAdminUserIds = AdminAccountQueries.SelectActiveAdminUserIds(_context);
                if (!await activeAdminUserIds.AnyAsync(id => id == adminActorId))
                    return PrivacyResult.Forbidden("An active administrator account is required.");

                if (await activeAdminUserIds.AnyAsync(id => id == userId) &&
                    await activeAdminUserIds.CountAsync() <= 1)
                    return PrivacyResult.Conflict("The last active administrator cannot be deleted.");
            }
            else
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
            }

            var plannedTransfers = await _automaticOwnership.PrepareTransfersAsync(userId, actorId: adminActorId,
                requireSuccessorForEveryWorkspace: true, CancellationToken.None, ownerIsBeingDeleted: true);
            if (plannedTransfers is null)
            {
                var hasWorkspaceWithoutSuccessor = await _context.WorkspaceMembers.AnyAsync(member =>
                    member.UserId == userId && member.Role == WorkspaceRole.Owner &&
                    member.Workspace.Type == WorkspaceType.Organization &&
                    !member.Workspace.Members.Any(successor => successor.Role == WorkspaceRole.Member &&
                        successor.User.LockoutEnd != AdminAccountQueries.AdministrativeLockoutEnd));

                return PrivacyResult.Conflict(hasWorkspaceWithoutSuccessor
                    ? "An organization you own has no eligible successor. Add an eligible member and transfer ownership before deleting your account."
                    : "Transfer ownership of every organization you own before deleting your account.");
            }
            transfers = plannedTransfers;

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

            if (await HasRecordsInAnotherPersonalWorkspaceAsync(userId, personalWorkspaceIds))
                return PrivacyResult.Conflict("Your account is linked to financial records in another personal workspace. Contact support to review these records before deleting your account.");

            var otherWorkspacesUseTheseCategories = await _context.Transactions.AnyAsync(transaction =>
                personalWorkspaceIds.Contains(transaction.Category.WorkspaceId) &&
                !personalWorkspaceIds.Contains(transaction.WorkspaceId)) ||
                await _context.Budgets.AnyAsync(budget =>
                    budget.Category != null &&
                    personalWorkspaceIds.Contains(budget.Category.WorkspaceId) &&
                    !personalWorkspaceIds.Contains(budget.WorkspaceId));

            if (otherWorkspacesUseTheseCategories)
                return PrivacyResult.Conflict("Other workspace records depend on your categories. Ask the workspace owner to review the affected category links before deleting your account.");

            if (transfers.Count > 0)
                await _context.SaveChangesAsync();

            await ClearOrganizationAttributionAsync(userId);
            await AnonymizeSentNotificationsAsync(currentUser);

            await _context.Notifications.Where(notification => notification.RecipientUserId == userId)
                .ExecuteDeleteAsync();

            // Transactions and budgets must go before their categories because those links do not cascade.
            await _context.Transactions.Where(row => personalWorkspaceIds.Contains(row.WorkspaceId))
                .ExecuteDeleteAsync();
            await _context.Budgets.Where(row => personalWorkspaceIds.Contains(row.WorkspaceId))
                .ExecuteDeleteAsync();

            var email = currentUser.Email;
            await _context.WorkspaceInvitations
                .Where(invitation => !personalWorkspaceIds.Contains(invitation.WorkspaceId) &&
                    (invitation.InviterUserId == userId ||
                        (email != null && invitation.InviteeEmail.ToUpper() == email.ToUpper())))
                .ExecuteDeleteAsync();
            var memberships = _context.WorkspaceMembers.Where(member => member.UserId == userId);
            workspaceIds = await memberships.Select(member => member.WorkspaceId).ToListAsync();
            await memberships.Where(member => !personalWorkspaceIds.Contains(member.WorkspaceId))
                .ExecuteDeleteAsync();

            // Owned workspaces cascade to their categories, goals, contributions, invitations and memberships.
            await _context.Workspaces.Where(workspace => personalWorkspaceIds.Contains(workspace.Id))
                .ExecuteDeleteAsync();

            // Delete the Identity account last, after its required workspace links are gone.
            var identityResult = await _userManager.DeleteAsync(currentUser);
            if (!identityResult.Succeeded)
            {
                await deletionTransaction.RollbackAsync();
                return PrivacyResult.Conflict("Account deletion failed. No changes were saved.");
            }
            await deletionTransaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return PrivacyResult.Conflict("Account deletion conflicted with another operation. Please retry.");
        }
        catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
        {
            // SQL Server already rolls back the transaction it selects as the deadlock victim.
            return PrivacyResult.Conflict("Account deletion conflicted with another operation. Please retry.");
        }
        await _hub.SendAdminDashboardChangedToAdminsAsync(_context);
        // A rollback must leave the user's group access intact.
        await RevokeWorkspaceGroupsAsync(userId, workspaceIds);
        if (isAdminDelete)
            _tracker.AbortConnections(userId);
        await _automaticOwnership.NotifyAsync(transfers);
        return PrivacyResult.Success(new
        {
            message = isAdminDelete
                ? "The user account and personal workspace data have been deleted."
                : "Your account and personal data have been deleted."
        });
    }

    private async Task RevokeWorkspaceGroupsAsync(string userId, List<int> workspaceIds)
    {
        var connections = _tracker.GetConnections(userId).ToArray();
        if (connections.Length == 0)
            return;

        // Include groups from former memberships in case a connection is still subscribed.
        var groupIds = workspaceIds.ToHashSet();
        try
        {
            groupIds.UnionWith(await _context.Workspaces.Select(workspace => workspace.Id).ToListAsync());
        }
        catch (Exception error)
        {
            _logger.LogError(error, "Could not look for stale workspace subscriptions after account deletion.");
        }

        foreach (var connection in connections)
        {
            foreach (var workspaceId in groupIds)
            {
                try
                {
                    await _hub.Groups.RemoveFromGroupAsync(connection, $"workspace_{workspaceId}");
                }
                catch (Exception error)
                {
                    _logger.LogError(error, "Could not revoke a SignalR subscription for workspace {WorkspaceId}.", workspaceId);
                }
            }
        }
    }

    private async Task<bool> HasRecordsInAnotherPersonalWorkspaceAsync(string userId, List<int> personalWorkspaceIds)
    {
        return await _context.Transactions.AnyAsync(row =>
                   row.CreatedByUserId == userId && row.Workspace.Type != WorkspaceType.Organization &&
                   !personalWorkspaceIds.Contains(row.WorkspaceId)) ||
               await _context.Categories.AnyAsync(row =>
                   row.CreatedByUserId == userId && row.Workspace.Type != WorkspaceType.Organization &&
                   !personalWorkspaceIds.Contains(row.WorkspaceId)) ||
               await _context.Budgets.AnyAsync(row =>
                   row.CreatedByUserId == userId && row.Workspace.Type != WorkspaceType.Organization &&
                   !personalWorkspaceIds.Contains(row.WorkspaceId)) ||
               await _context.SavingGoals.AnyAsync(row =>
                   row.CreatedByUserId == userId && row.Workspace.Type != WorkspaceType.Organization &&
                   !personalWorkspaceIds.Contains(row.WorkspaceId)) ||
               await _context.SavingGoalContributions.AnyAsync(row =>
                   row.CreatedByUserId == userId && row.SavingGoal.Workspace.Type != WorkspaceType.Organization &&
                   !personalWorkspaceIds.Contains(row.SavingGoal.WorkspaceId));
    }

    private async Task ClearOrganizationAttributionAsync(string userId)
    {
        // Clear the creator only. The financial values and workspace links stay as they are.
        await _context.Transactions
            .Where(row => row.CreatedByUserId == userId && row.Workspace.Type == WorkspaceType.Organization)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.CreatedByUserId, (string?)null));
        await _context.Categories
            .Where(row => row.CreatedByUserId == userId && row.Workspace.Type == WorkspaceType.Organization)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.CreatedByUserId, (string?)null));
        await _context.Budgets
            .Where(row => row.CreatedByUserId == userId && row.Workspace.Type == WorkspaceType.Organization)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.CreatedByUserId, (string?)null));
        await _context.SavingGoals
            .Where(row => row.CreatedByUserId == userId && row.Workspace.Type == WorkspaceType.Organization)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.CreatedByUserId, (string?)null));
        await _context.SavingGoalContributions
            .Where(row => row.CreatedByUserId == userId && row.SavingGoal.Workspace.Type == WorkspaceType.Organization)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.CreatedByUserId, (string?)null));
    }

    private async Task AnonymizeSentNotificationsAsync(ApplicationUser user)
    {
        var notices = await _context.Notifications
            .Where(row => row.ActorUserId == user.Id && row.RecipientUserId != user.Id)
            .ToListAsync();

        // Rebuild recognized messages without copying names, labels, or other stored text.
        foreach (var notice in notices)
        {
            notice.ActorUserId = null;
            notice.Msg = AnonymousNotificationMessage(notice.Msg, user.FullName);
        }

        if (notices.Count > 0)
            await _context.SaveChangesAsync();
    }

    private static string AnonymousNotificationMessage(string message, string actorName)
    {
        foreach (var (action, neutralMessage) in NotificationActions)
        {
            if (message.StartsWith($"{actorName} {action}", StringComparison.Ordinal))
                return neutralMessage;
        }

        return FormerMemberNotification;
    }

    internal static string GetUnattributedNotificationActorName(string message)
    {
        // Only the messages rewritten by account deletion identify a former actor.
        return message == FormerMemberNotification || NotificationActions.Any(action => action.NeutralMessage == message)
            ? "Deleted User"
            : "Anonymous User";
    }

    private const string FormerMemberNotification = "A former member performed a workspace action.";

    private static readonly (string Action, string NeutralMessage)[] NotificationActions =
    [
        ("transferred ownership of the workspace ", "Organization ownership was transferred."),
        ("removed ", "A workspace member was removed."),
        ("left the workspace ", "A member left a workspace."),
        ("invited you to the workspace ", "You were invited to a workspace."),
        ("accepted your invitation to the workspace ", "A workspace invitation you sent was accepted."),
        ("declined your invitation to the workspace ", "A workspace invitation you sent was declined."),
        ("cancelled the invitation to the workspace ", "A workspace invitation was cancelled."),
        ("created a transaction ", "A transaction was created."),
        ("updated a transaction ", "A transaction was updated."),
        ("deleted a transaction ", "A transaction was deleted."),
        ("created a category ", "A category was created."),
        ("updated a category name ", "A category was renamed."),
        ("deleted a category ", "A category was deleted."),
        ("created a budget ", "A budget was created."),
        ("updated a budget ", "A budget was updated."),
        ("deleted a budget ", "A budget was deleted."),
        ("created a saving goal ", "A saving goal was created."),
        ("updated a saving goal ", "A saving goal was updated."),
        ("deleted a saving goal ", "A saving goal was deleted."),
        ("contributed to a saving goal ", "A contribution was added to a saving goal."),
        ("deleted a contribution to the saving goal ", "A saving goal contribution was deleted."),
        ("updated the workspace's name ", "A workspace was renamed."),
        ("deleted the workspace ", "A workspace was deleted.")
    ];
}
