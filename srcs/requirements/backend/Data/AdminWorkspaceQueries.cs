using Microsoft.EntityFrameworkCore;
using backend.Dtos;
using backend.Models;

namespace backend.Data;

internal static class AdminWorkspaceQueries
{
    internal static IQueryable<AdminWorkspaceDto> SelectSummaries(IQueryable<Workspace> workspaces) =>
        workspaces.Select(workspace => new AdminWorkspaceDto
        {
            Id = workspace.Id,
            Name = workspace.Name,
            Type = workspace.Type,
            CreatedAt = workspace.CreatedAt,
            MemberCount = workspace.Members.Count,
            ActiveSharedGoals = workspace.Type == WorkspaceType.Organization
                ? workspace.SavingGoals.Count(goal => goal.SavedAmount < goal.TargetAmount)
                : 0,
            Owner = workspace.Members
                .Where(member => member.Role == WorkspaceRole.Owner)
                .OrderBy(member => member.Id)
                .Select(member => new AdminWorkspaceOwnerDto(member.UserId, member.User.FullName))
                .FirstOrDefault()
        });

    internal static async Task<List<AdminWorkspaceDetailsDto>> ReadDetailsAsync(
        AppDbContext context, IQueryable<Workspace> workspaces, CancellationToken cancellationToken)
    {
        var summaries = await SelectSummaries(workspaces)
            .OrderBy(workspace => workspace.Name)
            .ThenBy(workspace => workspace.Id)
            .ToListAsync(cancellationToken);
        if (summaries.Count == 0)
            return [];

        var workspaceIds = summaries.Select(workspace => workspace.Id).ToArray();
        var members = await context.WorkspaceMembers.AsNoTracking()
            .Where(member => workspaceIds.Contains(member.WorkspaceId))
            .OrderBy(member => member.Role)
            .ThenBy(member => member.User.FullName)
            .ThenBy(member => member.UserId)
            .Select(member => new
            {
                member.WorkspaceId,
                Details = new AdminWorkspaceMemberDto
                {
                    UserId = member.UserId,
                    Name = member.User.FullName,
                    Role = member.Role,
                    JoinedAt = member.JoinedAt
                }
            })
            .ToListAsync(cancellationToken);

        var organizationIds = summaries.Where(workspace => workspace.Type == WorkspaceType.Organization)
            .Select(workspace => workspace.Id).ToArray();
        var contributions = await context.SavingGoalContributions.AsNoTracking()
            .Where(contribution => organizationIds.Contains(contribution.SavingGoal.WorkspaceId))
            .GroupBy(contribution => new { contribution.SavingGoal.WorkspaceId, contribution.CreatedByUserId })
            .Select(group => new { group.Key.WorkspaceId, group.Key.CreatedByUserId, Amount = group.Sum(contribution => contribution.Amount) })
            .ToListAsync(cancellationToken);

        var membersByWorkspace = members.ToLookup(member => member.WorkspaceId, member => member.Details);
        var contributionsByWorkspace = contributions.ToLookup(row => row.WorkspaceId);
        var results = new List<AdminWorkspaceDetailsDto>(summaries.Count);
        foreach (var workspace in summaries)
        {
            var workspaceMembers = membersByWorkspace[workspace.Id].ToArray();
            var workspaceContributions = contributionsByWorkspace[workspace.Id];

            // Keep anonymized contributions in the workspace total, without assigning them to a member.
            var total = workspaceContributions.Sum(row => row.Amount);
            var contributionsByUser = workspaceContributions
                .Where(row => row.CreatedByUserId is not null)
                .ToDictionary(row => row.CreatedByUserId!, row => row.Amount);
            if (total > 0m)
            {
                foreach (var member in workspaceMembers)
                {
                    var amount = contributionsByUser.GetValueOrDefault(member.UserId);
                    member.ParticipationPercentage = Math.Round(amount / total * 100m, 2, MidpointRounding.AwayFromZero);
                }
            }

            results.Add(new AdminWorkspaceDetailsDto(workspace, workspaceMembers));
        }
        return results;
    }
}
