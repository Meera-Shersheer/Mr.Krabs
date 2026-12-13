using backend.Data;
using backend.Hubs;
using backend.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public sealed class AutomaticWorkspaceOwnership(
    AppDbContext context,
    WorkspaceOwnershipSettings settings,
    IHubContext<FinancialTrackerHub> hub,
    ILogger<AutomaticWorkspaceOwnership> logger)
{
    internal sealed record Transfer(int WorkspaceId, string? PreviousOwnerToNotify, string NewOwnerId);

    // The caller saves these changes inside the same transaction as the account action.
    internal async Task<List<Transfer>?> PrepareTransfersAsync(string ownerId, string? actorId,
        bool requireSuccessorForEveryWorkspace, CancellationToken cancellationToken, bool ownerIsBeingDeleted = false)
    {
        var enabled = (await settings.ReadAsync(cancellationToken)).Enabled;
        if (!enabled && !requireSuccessorForEveryWorkspace)
            return [];

        var ownedWorkspaces = context.WorkspaceMembers.Where(owner => owner.UserId == ownerId &&
            owner.Role == WorkspaceRole.Owner && owner.Workspace.Type == WorkspaceType.Organization);

        if (!enabled)
            return await ownedWorkspaces.AnyAsync(cancellationToken) ? null : [];

        var owners = await ownedWorkspaces
            .OrderBy(owner => owner.WorkspaceId)
            .Select(owner => new
            {
                Membership = owner,
                owner.Workspace.Name,
                OwnerCount = owner.Workspace.Members.Count(member => member.Role == WorkspaceRole.Owner),
                Successor = owner.Workspace.Members
                    .Where(member => member.Role == WorkspaceRole.Member &&
                        member.User.LockoutEnd != AdminAccountQueries.AdministrativeLockoutEnd)
                    .OrderBy(member => member.JoinedAt)
                    .ThenBy(member => member.Id)
                    .Select(member => new { Membership = member, member.User.FullName })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        if (requireSuccessorForEveryWorkspace &&
            owners.Any(owner => owner.OwnerCount != 1 || owner.Successor is null))
            return null;

        var transfers = new List<Transfer>();
        foreach (var owner in owners)
        {
            if (owner.OwnerCount != 1 || owner.Successor is not { } successor)
                continue;

            if (ownerIsBeingDeleted)
            {
                // Deletion removes this membership in bulk. Keep EF from deleting the tracked row again.
                context.Entry(owner.Membership).State = EntityState.Detached;
            }
            else
            {
                owner.Membership.Role = WorkspaceRole.Member;
                context.Notifications.Add(new Notification
                {
                    RecipientUserId = ownerId,
                    ActorUserId = actorId,
                    Msg = $"Ownership of {owner.Name} was automatically transferred to {successor.FullName}."
                });
            }

            successor.Membership.Role = WorkspaceRole.Owner;
            context.Notifications.Add(new Notification
            {
                RecipientUserId = successor.Membership.UserId,
                ActorUserId = actorId,
                Msg = $"You are now the owner of {owner.Name}."
            });
            transfers.Add(new Transfer(owner.Membership.WorkspaceId,
                ownerIsBeingDeleted ? null : ownerId, successor.Membership.UserId));
        }

        return transfers;
    }

    internal async Task NotifyAsync(IReadOnlyList<Transfer> transfers)
    {
        foreach (var transfer in transfers)
        {
            try
            {
                await hub.Clients.Group($"workspace_{transfer.WorkspaceId}").SendAsync("WorkspaceOwnershipUpdated");
                var recipients = transfer.PreviousOwnerToNotify is { } previousOwnerId
                    ? new[] { previousOwnerId, transfer.NewOwnerId }
                    : new[] { transfer.NewOwnerId };
                await hub.SendNotificationsUpdatedToUsersAsync(recipients);
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Ownership transfer committed for workspace {WorkspaceId}, but its live event failed.",
                    transfer.WorkspaceId);
            }
        }
    }
}
