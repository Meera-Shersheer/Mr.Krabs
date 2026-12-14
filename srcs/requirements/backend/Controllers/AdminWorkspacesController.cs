using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using backend.Data;
using backend.Dtos;
using backend.Services;
using backend.Hubs;
using backend.Models;

namespace backend.Controllers;

[Authorize(Policy = ActiveAdminRequirement.PolicyName)]
[Route("api/admin/workspaces")]
[ApiController]
public class AdminWorkspacesController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHubContext<FinancialTrackerHub> _hubContext;
    private readonly WorkspaceOwnershipSettings _ownershipSettings;

    public AdminWorkspacesController(AppDbContext context, UserManager<ApplicationUser> userManager,
        IHubContext<FinancialTrackerHub> hubContext, WorkspaceOwnershipSettings ownershipSettings)
    {
        _context = context;
        _userManager = userManager;
        _hubContext = hubContext;
        _ownershipSettings = ownershipSettings;
    }

    [HttpGet]
    [ProducesResponseType<List<AdminWorkspaceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<AdminWorkspaceDto>>> GetAllWorkspaces(CancellationToken cancellationToken)
    {
        var workspaces = await AdminWorkspaceQueries.SelectSummaries(_context.Workspaces.AsNoTracking())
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
        var results = await AdminWorkspaceQueries.ReadDetailsAsync(
            _context, _context.Workspaces.AsNoTracking().Where(workspace => workspace.Id == id), cancellationToken);
        var workspace = results.SingleOrDefault();
        if (workspace is null)
            return NotFound("Workspace not found.");

        Response.Headers.CacheControl = "no-store";
        return Ok(workspace);
    }

    [HttpGet("ownership-settings")]
    [ProducesResponseType<AdminWorkspaceOwnershipSettingsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AdminWorkspaceOwnershipSettingsDto>> GetOwnershipSettings(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _ownershipSettings.ReadAsync(cancellationToken));
    }

    [HttpPut("ownership-settings")]
    [ProducesResponseType<AdminWorkspaceOwnershipSettingsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminWorkspaceOwnershipSettingsDto>> UpdateOwnershipSettings(
        [FromBody] AdminUpdateWorkspaceOwnershipSettingsDto request, CancellationToken cancellationToken)
    {
        if (request.RowVersion is null || request.RowVersion.Length != 8)
            return BadRequest("A valid settings RowVersion is required.");

        if (!await _ownershipSettings.UpdateAsync(request, cancellationToken))
            return Conflict("Ownership settings were changed by another request. Reload and try again.");

        Response.Headers.CacheControl = "no-store";
        return Ok(await _ownershipSettings.ReadAsync(cancellationToken));
    }

    [HttpPost("{id}/owner")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> TransferOwnership(
        int id, [FromBody] AdminTransferWorkspaceOwnershipDto request, CancellationToken cancellationToken)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            if (!await AdminAccountQueries.SelectActiveAdminUserIds(_context)
                .AnyAsync(userId => userId == currentUser.Id, cancellationToken))
                return Forbid();

            var workspace = await _context.Workspaces.AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == id && row.Type == WorkspaceType.Organization, cancellationToken);
            if (workspace is null)
                return NotFound("Organization workspace not found.");

            var newOwnerId = request.NewOwnerUserId.Trim();
            var memberships = await _context.WorkspaceMembers
                .Where(member => member.WorkspaceId == id && (member.Role == WorkspaceRole.Owner || member.UserId == newOwnerId))
                .Select(member => new
                {
                    Membership = member,
                    Name = member.User.FullName,
                    member.User.LockoutEnd
                })
                .ToListAsync(cancellationToken);

            var owners = memberships.Where(member => member.Membership.Role == WorkspaceRole.Owner).ToList();
            if (owners.Count != 1)
                return Conflict("The workspace must have exactly one owner before ownership can be transferred.");

            var previousOwner = owners[0].Membership;
            if (string.Equals(previousOwner.UserId, newOwnerId, StringComparison.OrdinalIgnoreCase))
                return Conflict("The target user is already the workspace owner.");

            var newOwner = memberships.SingleOrDefault(member => member.Membership.Role == WorkspaceRole.Member);
            if (newOwner is null)
                return NotFound("The target user is not a member of this workspace.");

            if (newOwner.LockoutEnd == AdminAccountQueries.AdministrativeLockoutEnd)
                return Conflict("Ownership can only be transferred to an active member.");

            previousOwner.Role = WorkspaceRole.Member;
            newOwner.Membership.Role = WorkspaceRole.Owner;
            _context.Notifications.AddRange(
                new Notification
                {
                    RecipientUserId = previousOwner.UserId,
                    ActorUserId = currentUser.Id,
                    Msg = $"Ownership of {workspace.Name} was transferred to {newOwner.Name}."
                },
                new Notification
                {
                    RecipientUserId = newOwner.Membership.UserId,
                    ActorUserId = currentUser.Id,
                    Msg = $"You are now the owner of {workspace.Name}."
                });

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            await _hubContext.Clients.Group($"workspace_{id}").SendAsync("WorkspaceOwnershipUpdated");
            await _hubContext.SendNotificationsUpdatedToUsersAsync([previousOwner.UserId, newOwner.Membership.UserId]);
            return NoContent();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("Workspace ownership was modified by another request.");
        }
        catch (Exception exception) when (exception.GetBaseException() is SqlException { Number: 1205 })
        {
            return Conflict("Workspace ownership was modified by another request.");
        }
    }
}
