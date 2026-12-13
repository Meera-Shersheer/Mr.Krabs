using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.SignalR;
using backend.Data;
using backend.Models;
using backend.Dtos;
using backend.Hubs;

namespace backend.Controllers;

[Authorize]
[Route("api")]
[ApiController]
public class WorkspaceInvitationsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHubContext<FinancialTrackerHub> _hubContext;

    public WorkspaceInvitationsController(AppDbContext context, UserManager<ApplicationUser> userManager, IHubContext<FinancialTrackerHub> hubContext)
    {
        _context = context;
        _userManager = userManager;
        _hubContext = hubContext;

    }

    // the Invitee Views received invitations
    // GET /api/workspace-invitations/received
    [HttpGet("workspace-invitations/received")]
    public async Task<IActionResult> GetAllReceivedWorkspaceInvitations(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
    {
        if (!SearchValidation.IsValidPage(page, pageSize))
            return BadRequest("Invalid page or page size.");

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var invitations = _context.WorkspaceInvitations
            .AsNoTracking()
            .Where(i => i.InviteeEmail == currentUser.Email)
            .OrderByDescending(i => i.CreatedAt)
            .ThenByDescending(i => i.Id);

        var total = await invitations.CountAsync();
        var items = await invitations
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i => new WorkspaceInvitationDto
            {
               Id = i.Id,
               WorkspaceId = i.WorkspaceId,
               WorkspaceName = i.Workspace.Name,
               InviterUserId = i.InviterUserId,
               InviterName = i.Inviter.FullName,
               InviteeEmail = i.InviteeEmail,
               Status = i.Status,
               CreatedAt = i.CreatedAt,
               RowVersion = i.RowVersion
            })
            .ToListAsync();

        await transaction.CommitAsync();
        return Ok(new
        {
            page,
            pageSize,
            total,
            totalPages = SearchValidation.TotalPages(total, pageSize),
            items
        });
    }

    // the Inviter Views sent invitations
    // GET /api/workspaces/{workspaceId}/invitations
    [HttpGet("workspaces/{workspaceId}/invitations")]
    public async Task<IActionResult> GetAllSentWorkspaceInvitations(
        int workspaceId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
    {
        if (!SearchValidation.IsValidPage(page, pageSize))
            return BadRequest("Invalid page or page size.");

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await _context.Workspaces.AnyAsync(w => w.Id == workspaceId))
            return NotFound("Workspace not found.");
        var isOwner = await _context.WorkspaceMembers.AnyAsync(m =>
            m.WorkspaceId == workspaceId &&
            m.UserId == currentUser.Id &&
            m.Role == WorkspaceRole.Owner);
        if (!isOwner)
            return Forbid();

        var invitations = _context.WorkspaceInvitations
            .AsNoTracking()
            .Where(i => i.WorkspaceId == workspaceId)
            .OrderByDescending(i => i.CreatedAt)
            .ThenByDescending(i => i.Id);
        var total = await invitations.CountAsync();
        var items = await invitations
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i => new WorkspaceInvitationDto
            {
                Id = i.Id,
                WorkspaceId = i.WorkspaceId,
                WorkspaceName = i.Workspace.Name,
                InviterUserId = i.InviterUserId,
                InviterName = i.Inviter.FullName,
                InviteeEmail = i.InviteeEmail,
                Status = i.Status,
                CreatedAt = i.CreatedAt,
                RowVersion = i.RowVersion
            })
            .ToListAsync();

        await transaction.CommitAsync();
        return Ok(new
        {
            page,
            pageSize,
            total,
            totalPages = SearchValidation.TotalPages(total, pageSize),
            items
        });
    }

    // the inviter get a sent invitation by id
    // GET /api/workspaces/{workspaceId}/invitations/{id}
    [HttpGet("workspaces/{workspaceId}/invitations/{id}")]
    public async Task<ActionResult<WorkspaceInvitationDto>> GetWorkspaceInvitationById(int workspaceId, int id)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized(); 
        var workspaceExists = await _context.Workspaces
            .AnyAsync(w => w.Id == workspaceId);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");                            
        var workspaceInvitation = await _context.WorkspaceInvitations
            .Where(i => 
            i.WorkspaceId == workspaceId
            && i.Id == id)
            .Select(i => new WorkspaceInvitationDto
            {
               Id = i.Id,
               WorkspaceId = i.WorkspaceId,
               WorkspaceName = i.Workspace.Name,
               InviterUserId = i.InviterUserId,
               InviterName = i.Inviter.FullName,
               InviteeEmail = i.InviteeEmail,
               Status = i.Status,
               CreatedAt = i.CreatedAt,
               RowVersion = i.RowVersion
            })
            .FirstOrDefaultAsync();
        if (workspaceInvitation is null)
            return NotFound("Workspace invitation not found.");
        var isOwner = await _context.WorkspaceMembers
            .AnyAsync(m =>
                m.WorkspaceId == workspaceId &&
                m.UserId == currentUser.Id &&
                m.Role == WorkspaceRole.Owner);
        if (!isOwner)
            return Forbid();
        return Ok(workspaceInvitation);          
    }

    // the inviter send an invitation 
    // POST /api/workspaces/{workspaceId}/invitations
    [HttpPost("workspaces/{workspaceId}/invitations")]
    public async Task<ActionResult<WorkspaceInvitationDto>> CreateWorkspaceInvitation(int workspaceId, CreateWorkspaceInvitationDto w)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var workspace = await _context.Workspaces
            .FirstOrDefaultAsync(w => w.Id == workspaceId);
        if (workspace is null)
            return NotFound("Workspace does not exist.");
        var isOwner = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId &&
                member.Role == WorkspaceRole.Owner);
        if (isOwner is false)
            return Forbid();
        if (workspace.Type != WorkspaceType.Organization)
            return BadRequest("Invitations are only available for organization workspaces.");
        var invitee = await _userManager.FindByEmailAsync(w.InviteeEmail);
        if (invitee is null)
            return NotFound("User is not registered.");	
        var alreadyMember = await _context.WorkspaceMembers
            .AnyAsync(m => 
            m.UserId == invitee.Id
            && m.WorkspaceId == workspaceId);
        if (alreadyMember is true)
            return Conflict("User is already a member.");
        var pendingInvitation = await _context.WorkspaceInvitations
        .AnyAsync(i =>
            i.WorkspaceId == workspaceId &&
            i.InviteeEmail == invitee.Email &&
            i.Status == InvitationStatus.Pending);
        if (pendingInvitation)
            return Conflict("A pending invitation already exists.");  
        var invitation = new WorkspaceInvitation
        {
            WorkspaceId = workspaceId,
            Workspace = workspace,
            InviterUserId = currentUser.Id,
            Inviter = currentUser,
            InviteeEmail = invitee.Email!,
            Status = InvitationStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        _context.WorkspaceInvitations.Add(invitation);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You invited {invitee.FullName} to the workspace {workspace.Name}"                
            };        
        var recipientNotification = new Notification
            {
                RecipientUserId = invitee.Id,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} invited you to the workspace {workspace.Name}"                 
            };
        _context.Notifications.AddRange(actorNotification, recipientNotification);    
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException sqlException &&
                (sqlException.Number == 2601 ||
                sqlException.Number == 2627))
        {
            return Conflict("A pending invitation already exists.");
        }
        await _hubContext.Clients.User(currentUser.Id)
            .SendAsync("InvitationCreated");
        await _hubContext.Clients.User(currentUser.Id)
            .SendAsync("NotificationsUpdated");   
        await _hubContext.Clients.User(invitee.Id)
            .SendAsync("InvitationCreated");
        await _hubContext.Clients.User(invitee.Id)
            .SendAsync("NotificationsUpdated");              
        var invitationDto = new WorkspaceInvitationDto
        {
            Id = invitation.Id,
            WorkspaceId = invitation.WorkspaceId,
            WorkspaceName = invitation.Workspace.Name,
            InviterUserId = invitation.InviterUserId,
            InviterName = invitation.Inviter.FullName,
            InviteeEmail = invitation.InviteeEmail,
            Status = invitation.Status,
            CreatedAt = invitation.CreatedAt,
            RowVersion = invitation.RowVersion
        };
        return CreatedAtAction(
            nameof(GetWorkspaceInvitationById),
            new { workspaceId = workspaceId, id = invitation.Id },
            invitationDto
        );
    }

    // POST is used here because the endpoint is performing an operation and creating a new resource
    // POST /api/workspace-invitations/{id}/accept
    [HttpPost("workspace-invitations/{id}/accept")]
    public async Task<ActionResult<WorkspaceMemberDto>> AcceptWorkspaceInvitation(int id, WorkspaceInvitationActionDto dto)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var invitation = await _context.WorkspaceInvitations
            .Include(i => i.Workspace)
            .Include(i => i.Inviter)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (invitation is null)
            return NotFound("invitation not found");       
        if (invitation.InviteeEmail != currentUser.Email)
            return Forbid();
        if (invitation.Status != InvitationStatus.Pending)
            return Conflict("This invitation is no longer pending.");
        var alreadyMember = await _context.WorkspaceMembers
            .AnyAsync(m =>
                m.WorkspaceId == invitation.WorkspaceId &&
                m.UserId == currentUser.Id);
        if (alreadyMember)
            return Conflict("You are already a member of this workspace."); 
        if (dto.RowVersion is null || dto.RowVersion.Length != 8)
            return BadRequest("Invalid workspace invitation RowVersion.");            
        _context.Entry(invitation)
            .Property(i => i.RowVersion)
            .OriginalValue = dto.RowVersion;    
        invitation.Status = InvitationStatus.Accepted;           
        var workspaceMember = new WorkspaceMember
        {
            WorkspaceId = invitation.WorkspaceId,
            UserId = currentUser.Id,
            User = currentUser,
            Role = WorkspaceRole.Member
        };
        _context.WorkspaceMembers.Add(workspaceMember);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You accepted the invitation to the workspace {invitation.Workspace.Name}"                
            };        
        var recipientNotification = new Notification
            {
                RecipientUserId = invitation.Inviter.Id,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} accepted your invitation to the workspace {invitation.Workspace.Name}"                 
            };
        _context.Notifications.AddRange(actorNotification, recipientNotification);          
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException) // another request modified the invitation (RowVersion conflict)
        {
            return Conflict("This invitation was modified by another request.");
        }
        catch (DbUpdateException ex) // another request already created the same workspace membership (unique index violation)
            when (ex.InnerException is SqlException sqlException &&
                (sqlException.Number == 2601 ||
                sqlException.Number == 2627))
        {
            return Conflict("You are already a member of this workspace.");
        }
        await _hubContext.Clients.User(currentUser.Id)
            .SendAsync("InvitationAccepted");
        await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
        await _hubContext.Clients.User(currentUser.Id)
            .SendAsync("NotificationsUpdated");   
        await _hubContext.Clients.User(invitation.Inviter.Id)
            .SendAsync("InvitationAccepted");
        await _hubContext.Clients.User(invitation.Inviter.Id)
            .SendAsync("NotificationsUpdated");         
        var member = new WorkspaceMemberDto
        {
            Id = workspaceMember.Id,
            WorkspaceId = workspaceMember.WorkspaceId,
            UserId = workspaceMember.UserId,
            Name = workspaceMember.User.FullName,
            Email = workspaceMember.User.Email!,
            Role = workspaceMember.Role,
            JoinedAt = workspaceMember.JoinedAt,
            RowVersion = workspaceMember.RowVersion
        };
        return CreatedAtAction(
            nameof(WorkspaceMembersController.GetWorkspaceMemberById),
            "WorkspaceMembers",
            new { workspaceId = member.WorkspaceId, userId = member.UserId },
            member
        );
    }

    // POST is used here because the endpoint is performing an operation
    // POST /api/workspace-invitations/{id}/decline
    [HttpPost("workspace-invitations/{id}/decline")]
    public async Task<IActionResult> DeclineWorkspaceInvitation(int id, WorkspaceInvitationActionDto dto)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var invitation = await _context.WorkspaceInvitations
            .Include(i => i.Workspace)
            .Include(i => i.Inviter)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (invitation is null)
            return NotFound("invitation not found");       
        if (invitation.InviteeEmail != currentUser.Email)
            return Forbid();
        if (invitation.Status != InvitationStatus.Pending)
            return Conflict("This invitation is no longer pending.");
        if (dto.RowVersion is null || dto.RowVersion.Length != 8)
            return BadRequest("Invalid workspace invitation RowVersion.");               
        _context.Entry(invitation)
            .Property(i => i.RowVersion)
            .OriginalValue = dto.RowVersion;
        invitation.Status = InvitationStatus.Declined;
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You declined the invitation to the workspace {invitation.Workspace.Name}"                
            };        
        var recipientNotification = new Notification
            {
                RecipientUserId = invitation.Inviter.Id,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} declined your invitation to the workspace {invitation.Workspace.Name}"                 
            };
        _context.Notifications.AddRange(actorNotification, recipientNotification);
        if (!await TrySaveChangesAsync())
            return Conflict("This invitation was modified by another request.");
        await _hubContext.Clients.User(currentUser.Id)
            .SendAsync("InvitationDeclined");
        await _hubContext.Clients.User(currentUser.Id)
            .SendAsync("NotificationsUpdated");   
        await _hubContext.Clients.User(invitation.Inviter.Id)
            .SendAsync("InvitationDeclined");
        await _hubContext.Clients.User(invitation.Inviter.Id)
            .SendAsync("NotificationsUpdated");                       
        return NoContent();
    }

    // owner cancels an invitation
    // DELETE /api/workspaces/{workspaceId}/invitations/{id}
    [HttpDelete("workspaces/{workspaceId}/invitations/{id}")]
    public async Task<IActionResult>  DeleteWorkspaceInvitation(int workspaceId, int id, [FromQuery] byte[]? rowVersion)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var workspaceExists = await _context.Workspaces
            .AnyAsync(w => w.Id == workspaceId);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");               
        var invitation = await _context.WorkspaceInvitations
            .Include(i => i.Workspace)
            .Include(i => i.Inviter)
            .FirstOrDefaultAsync(i => i.WorkspaceId == workspaceId && i.Id == id);
        if (invitation is null)
            return NotFound("invitation not found");
        var isOwner = await _context.WorkspaceMembers
            .AnyAsync(m =>
                m.WorkspaceId == workspaceId &&
                m.UserId == currentUser.Id &&
                m.Role == WorkspaceRole.Owner);
        if (!isOwner)
            return Forbid();
        if (invitation.Status != InvitationStatus.Pending)
            return Conflict("Only pending invitations can be cancelled.");
        // consider keeping the invitation and changing its status to cancel 
        // invitation.Status = InvitationStatus.Cancelled;
        if (rowVersion is null || rowVersion.Length != 8)
            return BadRequest("Invalid workspace invitation RowVersion.");   
        _context.Entry(invitation)
            .Property(i => i.RowVersion)
            .OriginalValue = rowVersion;
        _context.WorkspaceInvitations.Remove(invitation);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You cancelled the invitation to the workspace {invitation.Workspace.Name}"                
            }; 
        _context.Notifications.Add(actorNotification);     
        var invitee = await _userManager.FindByEmailAsync(invitation.InviteeEmail);           
        if (invitee is not null)
        {
            var recipientNotification = new Notification
            {
                RecipientUserId = invitee.Id,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} cancelled your invitation to the workspace {invitation.Workspace.Name}"
            };
            _context.Notifications.Add(recipientNotification);
        }     
        if (!await TrySaveChangesAsync())
            return Conflict("This invitation was modified by another request.");
        await _hubContext.Clients.User(currentUser.Id)
            .SendAsync("InvitationCancelled");
        await _hubContext.Clients.User(currentUser.Id)
            .SendAsync("NotificationsUpdated");
        if (invitee is not null)
        {
            await _hubContext.Clients.User(invitee.Id)
                .SendAsync("InvitationCancelled");
            await _hubContext.Clients.User(invitee.Id)
                .SendAsync("NotificationsUpdated");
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

// - Workspace-scoped (inviter):
// - POST /api/workspaces/{workspaceId}/invitations
// - GET /api/workspaces/{workspaceId}/invitations
// - GET /api/workspaces/{workspaceId}/invitations/{id}
// - DELETE /api/workspaces/{workspaceId}/invitations/{id}

// - Invitation-scoped (invitee):
// - GET /api/workspace-invitations/received
// - POST /api/workspace-invitations/{id}/accept
// - POST /api/workspace-invitations/{id}/decline