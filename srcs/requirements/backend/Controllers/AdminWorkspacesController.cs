using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using backend.Data;
using backend.Dtos;
using backend.Models;

namespace backend.Controllers;

// TODO(auth-merge): Enforce Admin role/policy authorization after merging auth branch
[Route("api/admin/workspaces")]
[ApiController]
public class AdminWorkspacesController : ControllerBase
{
    private readonly AppDbContext _context;

    public AdminWorkspacesController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    [ProducesResponseType<List<AdminWorkspaceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<AdminWorkspaceDto>>> GetAllWorkspaces(CancellationToken cancellationToken)
    {
        var workspaces = await SelectWorkspaceSummaries(_context.Workspaces.AsNoTracking())
            .OrderBy(workspace => workspace.Name)
            .ThenBy(workspace => workspace.Id)
            .ToListAsync(cancellationToken);

        Response.Headers.CacheControl = "no-store";
        return Ok(workspaces);
    }

    [HttpGet("{id}")]
    [ProducesResponseType<AdminWorkspaceDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminWorkspaceDetailsDto>> GetWorkspace(int id, CancellationToken cancellationToken)
    {
        var workspace = await SelectWorkspaceSummaries(_context.Workspaces.AsNoTracking().Where(workspace => workspace.Id == id))
            .SingleOrDefaultAsync(cancellationToken);

        if (workspace is null)
            return NotFound("Workspace not found.");

        var members = await _context.WorkspaceMembers.AsNoTracking()
            .Where(member => member.WorkspaceId == id)
            .OrderBy(member => member.Role)
            .ThenBy(member => member.User.FullName)
            .ThenBy(member => member.UserId)
            .Select(member => new AdminWorkspaceMemberDto
            {
                UserId = member.UserId,
                Name = member.User.FullName,
                Role = member.Role,
                JoinedAt = member.JoinedAt
            })
            .ToListAsync(cancellationToken);

        if (workspace.Type == WorkspaceType.Organization)
        {
            var contributions = await _context.SavingGoalContributions.AsNoTracking()
                .Where(contribution => contribution.SavingGoal.WorkspaceId == id)
                .GroupBy(contribution => contribution.CreatedByUserId)
                .Select(group => new { UserId = group.Key, Amount = group.Sum(contribution => contribution.Amount) })
                .ToDictionaryAsync(row => row.UserId, row => row.Amount, cancellationToken);

            // The workspace total includes contributions from people who have since left.
            var totalContributions = contributions.Values.Sum();
            if (totalContributions > 0m)
            {
                foreach (var member in members)
                {
                    var amount = contributions.GetValueOrDefault(member.UserId);
                    member.ParticipationPercentage = Math.Round(amount / totalContributions * 100m, 2, MidpointRounding.AwayFromZero);
                }
            }
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(new AdminWorkspaceDetailsDto(workspace, members));
    }

    private static IQueryable<AdminWorkspaceDto> SelectWorkspaceSummaries(IQueryable<Workspace> workspaces) =>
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
}
