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
[Route("api/workspaces/{workspaceId}/members")]
[ApiController]
public class WorkspaceMembersController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHubContext<FinancialTrackerHub> _hubContext;
    private readonly ConnectionTracker _tracker;

    public WorkspaceMembersController(AppDbContext context, UserManager<ApplicationUser> userManager, IHubContext<FinancialTrackerHub> hubContext, ConnectionTracker tracker)
    {
        _context = context;
        _userManager = userManager;
        _hubContext = hubContext;
        _tracker = tracker;
    }

    // GET /api/workspaces/{workspaceId}/members
    [HttpGet]
    public async Task<ActionResult<List<WorkspaceMemberDto>>> GetAllWorkspaceMembers(int workspaceId)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized(); 
        var workspaceExists = await _context.Workspaces
        .AnyAsync(w => w.Id == workspaceId);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");              
        var isMember = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId);
        if (!isMember)
            return Forbid(); // not a member of workspace
        var members = await _context.WorkspaceMembers
            .Where(member => member.WorkspaceId == workspaceId)
            .Select(member => new WorkspaceMemberDto
            {
                Id = member.Id,
                WorkspaceId = member.WorkspaceId,
                UserId = member.UserId,
                Name = member.User.FullName,
                Email = member.User.Email!,                
                Role = member.Role,
                JoinedAt = member.JoinedAt,
                RowVersion = member.RowVersion
            })    
            .ToListAsync();
        return Ok(members);
    }


    // GET /api/workspaces/{workspaceId}/members/{userId}
    [HttpGet("{userId}")]
    public async Task<ActionResult<WorkspaceMemberDto>> GetWorkspaceMemberById(int workspaceId, string userId)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized(); 
        var workspaceExists = await _context.Workspaces
        .AnyAsync(w => w.Id == workspaceId);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");                 
        var isMember = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId);
        if (!isMember)
            return Forbid();     
        var workspaceMember = await _context.WorkspaceMembers
            .Where(member => 
            member.WorkspaceId == workspaceId
            && member.UserId == userId)
            .Select(member => new WorkspaceMemberDto
            {
                Id = member.Id,
                WorkspaceId = member.WorkspaceId,
                UserId = member.UserId,
                Name = member.User.FullName,
                Email = member.User.Email!,                 
                Role = member.Role,
                JoinedAt = member.JoinedAt,
                RowVersion = member.RowVersion
            })    
            .FirstOrDefaultAsync();
        if (workspaceMember is null)
            return NotFound("Not a member of workspace");
        return Ok(workspaceMember);
    }    

    // transfer ownership
    // POST is used here because the endpoint is performing an operation
    // POST /api/workspaces/{workspaceId}/members/{userId}/owner
    [HttpPost("{userId}/owner")]
    public async Task<IActionResult> UpdateWorkspaceMember(int workspaceId, string userId, TransferWorkspaceOwnershipDto dto)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var workspaceExists = await _context.Workspaces
            .AnyAsync(w => 
            w.Id == workspaceId &&
            w.Type == WorkspaceType.Organization);
        if (workspaceExists is false)
            return NotFound("Workspace not found."); 
        var currentOwner = await _context.WorkspaceMembers
            .Include(member => member.User) // because im using it in the notification msg and i wanna make sure its loaded
            .FirstOrDefaultAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Owner);
        if (currentOwner is null)
            return Forbid();
        if (currentUser.Id == userId)
            return Conflict("You are already the workspace owner.");             
        var newOwner = await _context.WorkspaceMembers
            .Include(member => member.User) // because im using it in the notification msg and i wanna make sure its loaded
            .Include(member => member.Workspace)
            .FirstOrDefaultAsync(member =>
                member.UserId == userId &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Member);
        if (newOwner is null)
            return NotFound("Target user is not a member of this workspace.");
		if (dto.CurrentOwnerRowVersion is null || dto.CurrentOwnerRowVersion.Length != 8)
			return BadRequest("Invalid CurrentOwner RowVersion.");	          
		if (dto.NewOwnerRowVersion is null || dto.NewOwnerRowVersion.Length != 8)
			return BadRequest("Invalid NewOwner RowVersion.");	                 
        _context.Entry(currentOwner)
            .Property(member => member.RowVersion)
            .OriginalValue = dto.CurrentOwnerRowVersion;
        _context.Entry(newOwner)
            .Property(member => member.RowVersion)
            .OriginalValue = dto.NewOwnerRowVersion;
        currentOwner.Role = WorkspaceRole.Member;
        newOwner.Role = WorkspaceRole.Owner;
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You transferred the ownership of the workspace {newOwner.Workspace.Name} to {newOwner.User.FullName}"                 
            }; 
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentOwner.User.FullName} transferred ownership of the workspace {newOwner.Workspace.Name} to {newOwner.User.FullName}"               
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);        
        if (!await TrySaveChangesAsync())
            return Conflict("Workspace ownership was modified by another request.");
        await _hubContext.Clients.Group($"workspace_{workspaceId}")
            .SendAsync("WorkspaceOwnershipUpdated");
        await _hubContext.SendNotificationsUpdatedToUsersAsync(
            recipientNotifications.Select(notification => notification.RecipientUserId)
                .Append(currentUser.Id));
        return NoContent();   
    }

    // The Owner removes members 
    // The Owner cannot remove themselves through this endpoint
    // DELETE /api/workspaces/{workspaceId}/members/{userId}
    [HttpDelete("{userId}")]
    public async Task<IActionResult>  DeleteWorkspaceMemberByRemoving(int workspaceId, string userId, [FromQuery] byte[]? rowVersion)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var workspaceExists = await _context.Workspaces
            .AnyAsync(w => 
            w.Id == workspaceId &&
            w.Type == WorkspaceType.Organization);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");             
        var owner = await _context.WorkspaceMembers
            .Include(member => member.User)
            .FirstOrDefaultAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Owner);
        if (owner is null)
            return Forbid(); 
        if (currentUser.Id == userId)
            return Conflict("The owner cannot remove themselves.");    
        var workspaceMember = await _context.WorkspaceMembers
            .Include(member => member.User)
            .Include(member => member.Workspace)
            .FirstOrDefaultAsync(member =>
                member.UserId == userId &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Member);
        if (workspaceMember is null)
            return NotFound("workspace Member not found"); 
        if (rowVersion is null || rowVersion.Length != 8)
            return BadRequest("Invalid workspace Member RowVersion.");
        _context.Entry(workspaceMember)
            .Property(member => member.RowVersion)
            .OriginalValue = rowVersion;
        _context.WorkspaceMembers.Remove(workspaceMember);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You removed {workspaceMember.User.FullName} from the workspace {workspaceMember.Workspace.Name}"               
            }; 
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{owner.User.FullName} removed {(m.UserId == workspaceMember.UserId ? "you" : workspaceMember.User.FullName)} from the workspace {workspaceMember.Workspace.Name}"
            })
            .ToListAsync();    
        _context.Notifications.AddRange(recipientNotifications);                       
        if (!await TrySaveChangesAsync())
            return Conflict("The workspace member was modified by another request.");
        await _hubContext.Clients.Group($"workspace_{workspaceId}")
            .SendAsync("WorkspaceMemberDeleted");
        await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
        await _hubContext.SendNotificationsUpdatedToUsersAsync(
            recipientNotifications.Select(notification => notification.RecipientUserId)
                .Append(currentUser.Id));
        var userConnectionIds = _tracker.GetConnections(userId);
        foreach (var connectionId in userConnectionIds)
        {
            await _hubContext.Groups.RemoveFromGroupAsync(connectionId, $"workspace_{workspaceId}");
        }              
        return NoContent();  
    }     

    // members leaving
    // DELETE /api/workspaces/{workspaceId}/members/me
    [HttpDelete("me")]
    public async Task<IActionResult>  DeleteWorkspaceMemberByLeaving(int workspaceId, [FromQuery] byte[]? rowVersion)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized(); 
        var workspaceExists = await _context.Workspaces
            .AnyAsync(w => 
            w.Id == workspaceId &&
            w.Type == WorkspaceType.Organization);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");                
        var workspaceMember = await _context.WorkspaceMembers
            .Include(member => member.User)
            .Include(member => member.Workspace)
            .FirstOrDefaultAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Member);
        if (workspaceMember is null)
            return NotFound("workspace Member not found"); 
        if (rowVersion is null || rowVersion.Length != 8)
            return BadRequest("Invalid workspace Member RowVersion.");
        _context.Entry(workspaceMember)
            .Property(member => member.RowVersion)
            .OriginalValue = rowVersion;
        _context.WorkspaceMembers.Remove(workspaceMember);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You left the workspace {workspaceMember.Workspace.Name}"                
            }; 
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{workspaceMember.User.FullName} left the workspace {workspaceMember.Workspace.Name}"                
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);         
        if (!await TrySaveChangesAsync())
            return Conflict("Your workspace membership was modified by another request.");
        await _hubContext.Clients.Group($"workspace_{workspaceId}")
            .SendAsync("WorkspaceMemberLeft");
        await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
        await _hubContext.SendNotificationsUpdatedToUsersAsync(
            recipientNotifications.Select(notification => notification.RecipientUserId)
                .Append(currentUser.Id));
        var userConnectionIds = _tracker.GetConnections(currentUser.Id);
        foreach (var connectionId in userConnectionIds)
        {
            await _hubContext.Groups.RemoveFromGroupAsync(connectionId, $"workspace_{workspaceId}");
        }                
        return NoContent();                
    }
    private async Task<bool> TrySaveChangesAsync()
    {
        try
        {
            await _context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }    
}


// Forbid() → 403 Forbidden
// "You are not allowed to perform this operation."
// Think of it as a permissions problem.

// Conflict() → 409 Conflict
// "Your request conflicts with the current state of the resource
//  or the application's business rules."
// The user might have permission to perform the operation, 
// but the requested operation cannot be performed because of the current state.
// Think of it as a resource-state or business-rule problem.
