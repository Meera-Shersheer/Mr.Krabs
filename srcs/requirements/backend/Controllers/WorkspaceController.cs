using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using backend.Data;
using backend.Models;
using backend.Dtos;
using backend.Hubs;
using backend.Services;

namespace backend.Controllers;

[Authorize]
[Route("api/[controller]")]
[ApiController]
public class WorkspacesController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    // IHubContext: allows your backend code to communicate with connected clients without being inside a Hub.
    private readonly IHubContext<FinancialTrackerHub> _hubContext;
    private readonly ConnectionTracker _tracker;

    public WorkspacesController(AppDbContext context, UserManager<ApplicationUser> userManager, IHubContext<FinancialTrackerHub> hubContext, ConnectionTracker tracker)
    {
        _context = context;
        _userManager = userManager;
        _hubContext = hubContext;
        _tracker = tracker;
    }

    // Get the authenticated user's personal workspace that is created automatically at sign up
    // GET	/api/workspaces/personal
    [HttpGet("personal")]
    public async Task<ActionResult<WorkspaceDto>> GetPersonalWorkspace()
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var personalWorkspace = await _context.WorkspaceMembers
            .Where(member =>
            member.UserId == currentUser.Id
            && member.Workspace.Type == WorkspaceType.Personal)
            .Select(member => new WorkspaceDto
            {
                Id = member.Workspace.Id,
                Name = member.Workspace.Name,
                Type = member.Workspace.Type,
                IsOwner = member.Role == WorkspaceRole.Owner,
                CreatedAt = member.Workspace.CreatedAt,
                RowVersion = member.Workspace.RowVersion
            })
            .FirstOrDefaultAsync();
        if (personalWorkspace is null)
            return NotFound("personal Workspace not found.");
        return Ok(personalWorkspace);
    }


    // Get all organization workspaces the user belongs to
    // GET	/api/workspaces/organizations
    [HttpGet("organizations")]
    public async Task<ActionResult<List<WorkspaceDto>>> GetAllOrganizationWorkspaces()
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var OrgWorkspaces = await _context.WorkspaceMembers
            .Where(member =>
            member.UserId == currentUser.Id
            && member.Workspace.Type == WorkspaceType.Organization)
            .Select(member => new WorkspaceDto
            {
                Id = member.Workspace.Id,
                Name = member.Workspace.Name,
                Type = member.Workspace.Type,
                IsOwner = member.Role == WorkspaceRole.Owner,
                CreatedAt = member.Workspace.CreatedAt,
                RowVersion = member.Workspace.RowVersion
            })
            .ToListAsync();
        return Ok(OrgWorkspaces);
    }

    // Get a workspace by id
    // GET	/api/workspaces/{id}
    [HttpGet("{id}")]
    public async Task<ActionResult<WorkspaceDto>> GetWorkspaceById(int id)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var workspaceExists = await _context.Workspaces
        .AnyAsync(w => w.Id == id);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");
        var workspace = await _context.WorkspaceMembers
            .Where(member =>
            member.UserId == currentUser.Id
            && member.WorkspaceId == id)
            .Select(member => new WorkspaceDto
            {
                Id = member.Workspace.Id,
                Name = member.Workspace.Name,
                Type = member.Workspace.Type,
                IsOwner = member.Role == WorkspaceRole.Owner,
                CreatedAt = member.Workspace.CreatedAt,
                RowVersion = member.Workspace.RowVersion
            })
            .FirstOrDefaultAsync();
        if (workspace is null)
            return Forbid(); // user is not a member
        return Ok(workspace);
    }

    // Create an organization workspace
    // POST	/api/workspaces
    [HttpPost]
    public async Task <ActionResult<WorkspaceDto>> CreateWorkspace(CreateWorkspaceDto w)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var workspace = new Workspace
        {
            Name = w.Name,
            Type = WorkspaceType.Organization
        };
        var member = new WorkspaceMember
        {
            Workspace = workspace, //because the id is not generated yet and i need to reference it
            UserId = currentUser.Id,
            Role = WorkspaceRole.Owner
        };
        var actorNotification = new Notification
        {
            RecipientUserId = currentUser.Id,
            ActorUserId = currentUser.Id,
            Msg = $"You created a workspace named {w.Name}"
        };
        _context.Workspaces.Add(workspace);
        _context.WorkspaceMembers.Add(member);
        _context.Notifications.Add(actorNotification);
        await _context.SaveChangesAsync();
        await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
        // SQL Server generates the initial RowVersion when the workspace is inserted.
        // EF Core retrieves it after SaveChangesAsync().
        var workspaceDto = new WorkspaceDto
        {
            Id = workspace.Id,
            Name = workspace.Name,
            Type = workspace.Type,
            IsOwner = member.Role == WorkspaceRole.Owner,
            CreatedAt = workspace.CreatedAt,
            RowVersion = workspace.RowVersion
        };
        await _hubContext.Clients.User(currentUser.Id)
            .SendAsync("WorkspaceCreated");
        await _hubContext.Clients.User(currentUser.Id)
            .SendAsync("NotificationsUpdated");
        return CreatedAtAction(
            nameof(GetWorkspaceById),
            new { id = workspaceDto.Id},
            workspaceDto
        );
    }

    // Update workspace details
    // PUT	/api/workspaces/{id}
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateWorkspace(int id, UpdateWorkspaceDto w)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var workspaceExists = await _context.Workspaces
        .AnyAsync(w => w.Id == id);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");
        var workspace = await _context.WorkspaceMembers
            .Where(member =>
            member.UserId == currentUser.Id
            && member.WorkspaceId == id
            && member.Role == WorkspaceRole.Owner)
            .Select(member => member.Workspace)
            .FirstOrDefaultAsync();
        if (workspace is null)
            return Forbid(); // User is not the workspace owner
		if (w.RowVersion is null || w.RowVersion.Length != 8)
			return BadRequest("Invalid workspace RowVersion.");
        // telling ef core to use the version received from the frontend
        _context.Entry(workspace)
            .Property(ws => ws.RowVersion)
            .OriginalValue = w.RowVersion;
        string oldName = workspace.Name;
        workspace.Name = w.Name;
        var actorNotification = new Notification
        {
            RecipientUserId = currentUser.Id,
            ActorUserId = currentUser.Id,
            Msg = $"You updated the workspace's name from {oldName} to {w.Name}"
        };
        _context.Notifications.Add(actorNotification);
        var recipientNotifications =  await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == id
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} updated the workspace's name from {oldName} to {w.Name}"
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("Workspace was modified by another request. Please refresh and try again.");
        }
        await _hubContext.Clients.Group($"workspace_{id}")
            .SendAsync("WorkspaceUpdated");
        await _hubContext.SendNotificationsUpdatedToUsersAsync(
            recipientNotifications.Select(notification => notification.RecipientUserId)
                .Append(currentUser.Id));
        return NoContent();
    }

    // Delete an organization workspace
    // user cant delete a personal workspace
    // DELETE /api/workspaces/{id}?rowVersion=...
    [HttpDelete("{id}")]
    public async Task<IActionResult>  DeleteWorkspace(int id, [FromQuery] byte[]? rowVersion)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, HttpContext.RequestAborted);
        var workspaceExists = await _context.Workspaces
        .AnyAsync(w => w.Id == id);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");
        var workspace = await _context.WorkspaceMembers
            .Where(member =>
            member.UserId == currentUser.Id
            && member.WorkspaceId == id
            && member.Role == WorkspaceRole.Owner
            && member.Workspace.Type == WorkspaceType.Organization)
            .Select(member => member.Workspace)
            .FirstOrDefaultAsync();
        if (workspace is null)
            return Forbid(); // User is not the workspace owner or  not org workspace
        if (rowVersion is null || rowVersion.Length != 8)
			return BadRequest("Invalid workspace RowVersion.");
        var workspaceMemberUserIds = await _context.WorkspaceMembers
            .Where(member => member.WorkspaceId == id)
            .Select(member => member.UserId)
            .ToListAsync();
        // Use the version received from the frontend
        _context.Entry(workspace)
            .Property(ws => ws.RowVersion)
            .OriginalValue = rowVersion;
        _context.Workspaces.Remove(workspace);
        var actorNotification = new Notification
        {
            RecipientUserId = currentUser.Id,
            ActorUserId = currentUser.Id,
            Msg = $"You deleted the workspace {workspace.Name}"
        };
        _context.Notifications.Add(actorNotification);
        var recipientNotifications =  await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == id
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} deleted the workspace {workspace.Name}"
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);
        try
        {
            await _context.SaveChangesAsync(HttpContext.RequestAborted);
            await transaction.CommitAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("Workspace was modified or deleted by another request. Please refresh and try again.");
        }
        catch (Exception exception) when (
            exception.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
        {
            return Conflict("The workspace changed during deletion. Please reload and try again.");
        }
        await _hubContext.Clients.Group($"workspace_{id}")
            .SendAsync("WorkspaceDeleted");
        await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
        await _hubContext.SendNotificationsUpdatedToUsersAsync(
            recipientNotifications.Select(notification => notification.RecipientUserId)
                .Append(currentUser.Id));
        foreach (var memberUserId in workspaceMemberUserIds)
        {
            foreach (var connectionId in _tracker.GetConnections(memberUserId))
            {
                await _hubContext.Groups.RemoveFromGroupAsync(connectionId, $"workspace_{id}");
            }
        }
        return NoContent();
    }

}
