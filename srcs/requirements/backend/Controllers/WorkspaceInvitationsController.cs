using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using backend.Data;
using backend.Models;
using backend.Dtos;
using System.Reflection.Metadata.Ecma335;
namespace backend.Controllers;

[Authorize]
[Route("api/[controller]")]
[ApiController]
public class WorkspaceInvitationsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public WorkspaceInvitationsController(AppDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // the Invitee Views received invitations
    // GET /api/workspaceinvitations/received
    [HttpGet("received")]
    public async Task<ActionResult<List<WorkspaceInvitationDto>>> GetAllReceivedWorkspaceInvitations()
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized(); 
        var workspaceInvitations = await _context.WorkspaceInvitations
            .Where(i => i.InviteeEmail == currentUser.Email)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new WorkspaceInvitationDto
            {
               Id = i.Id,
               WorkspaceId = i.WorkspaceId,
               WorkspaceName = i.Workspace.Name,
               InviterUserId = i.InviterUserId,
               InviterName = i.Inviter.FullName,
               InviteeEmail = i.InviteeEmail,
               Status = i.Status,
               CreatedAt = i.CreatedAt
            })
            .ToListAsync();
        return Ok(workspaceInvitations);
    }

    // the Inviter Views sent invitations
    // GET /api/workspaceinvitations/sent
    [HttpGet("sent")]
    public async Task<ActionResult<List<WorkspaceInvitationDto>>> GetAllSentWorkspaceInvitations()
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized(); 
        var workspaceInvitations = await _context.WorkspaceInvitations
            .Where(i => i.InviterUserId == currentUser.Id)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new WorkspaceInvitationDto
            {
               Id = i.Id,
               WorkspaceId = i.WorkspaceId,
               WorkspaceName = i.Workspace.Name,
               InviterUserId = i.InviterUserId,
               InviterName = i.Inviter.FullName,
               InviteeEmail = i.InviteeEmail,
               Status = i.Status,
               CreatedAt = i.CreatedAt
            })
            .ToListAsync();
        return Ok(workspaceInvitations);        
    }

    // GET /api/workspaceinvitations/{id}
    [HttpGet("{id}")]
    public async Task<ActionResult<WorkspaceInvitationDto>> GetWorkspaceInvitationById(int id)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized(); 
        var workspaceInvitation = await _context.WorkspaceInvitations
            .Where(i => 
            i.Id == id
            && (i.InviterUserId == currentUser.Id 
            || i.InviteeEmail == currentUser.Email))
            .Select(i => new WorkspaceInvitationDto
            {
               Id = i.Id,
               WorkspaceId = i.WorkspaceId,
               WorkspaceName = i.Workspace.Name,
               InviterUserId = i.InviterUserId,
               InviterName = i.Inviter.FullName,
               InviteeEmail = i.InviteeEmail,
               Status = i.Status,
               CreatedAt = i.CreatedAt
            })
            .FirstOrDefaultAsync();
        if (workspaceInvitation is null)
            return NotFound();
        return Ok(workspaceInvitation);          
    }

    // the inviter send an invitation 
    // POST /api/workspaceinvitations
    [HttpPost]
    public async Task<ActionResult<WorkspaceInvitationDto>> CreateWorkspaceInvitation(CreateWorkspaceInvitationDto w)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var workspaceExist = await _context.Workspaces.AnyAsync(s => s.Id == w.WorkspaceId);
        if (workspaceExist is false)
            return NotFound("workspace does not exist.");
        var isOwner = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == w.WorkspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Owner);
        if (isOwner is false)
            return NotFound("User is not the owner of the Org");
        var invitee = await _userManager.FindByEmailAsync(w.InviteeEmail);
        if (invitee is null)
            return NotFound("User is not registered.");	
        var alreadyMember = await _context.WorkspaceMembers.AnyAsync(m => m.UserId == invitee.Id
            && m.WorkspaceId == w.WorkspaceId);
        if (alreadyMember is true)
            return BadRequest("User is already a member.");
        var pendingInvitation = await _context.WorkspaceInvitations
        .AnyAsync(i =>
            i.WorkspaceId == w.WorkspaceId &&
            i.InviteeEmail == invitee.Email &&
            i.Status == InvitationStatus.Pending);
        if (pendingInvitation)
            return BadRequest("A pending invitation already exists.");  
        var invitation = new WorkspaceInvitation
        {
            WorkspaceId = w.WorkspaceId,
            InviterUserId = currentUser.Id,
            InviteeEmail = invitee.Email!,
            Status = InvitationStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        _context.WorkspaceInvitations.Add(invitation);
        await _context.SaveChangesAsync();  
        var invitationDto = new WorkspaceInvitationDto
        {
            Id = invitation.Id,
            WorkspaceId = invitation.WorkspaceId,
            WorkspaceName = invitation.Workspace.Name,
            InviterUserId = invitation.InviterUserId,
            InviterName = invitation.Inviter.FullName,
            InviteeEmail = invitation.InviteeEmail,
            Status = invitation.Status,
            CreatedAt = invitation.CreatedAt
        };
        return CreatedAtAction(
            nameof(GetWorkspaceInvitationById),
            new { id = invitation.Id },
            invitationDto
        );
    }


    // POST /api/workspaceinvitations/{id}/accept
    [HttpPost("{id}/accept")]
    public async Task<ActionResult<WorkspaceMemberDto>> AcceptWorkspaceInvitation(int id)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var invitation = await _context.WorkspaceInvitations
            .FirstOrDefaultAsync(i => i.Id == id);
        if (invitation is null)
            return NotFound("invitation not found");       
        if (invitation.InviteeEmail != currentUser.Email)
            return Forbid();
        if (invitation.Status == InvitationStatus.Pending)
            invitation.Status = InvitationStatus.Accepted;
        else
            return BadRequest("Invitation Status is not Pending");
        var workspaceMember = new WorkspaceMember
        {
            WorkspaceId = invitation.WorkspaceId,
            UserId = currentUser.Id,
            Role = WorkspaceRole.Member
        };
        _context.WorkspaceMembers.Add(workspaceMember);
        await _context.SaveChangesAsync();
        var member = new WorkspaceMemberDto
        {
            Id = workspaceMember.Id,
            WorkspaceId = workspaceMember.WorkspaceId,
            UserId = workspaceMember.UserId,
            Role = workspaceMember.Role,
            JoinedAt = workspaceMember.JoinedAt
        };
        return CreatedAtAction(
            nameof(WorkspaceMembersController.GetWorkspaceMemberById),
            "WorkspaceMembers",
            new { id = member.Id },
            member
        );
    }

    // POST /api/workspaceinvitations/{id}/decline
    [HttpPost("{id}/decline")]
    public async Task<ActionResult<WorkspaceMemberDto>> DeclineWorkspaceInvitation(int id)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var invitation = await _context.WorkspaceInvitations
            .FirstOrDefaultAsync(i => i.Id == id);
        if (invitation is null)
            return NotFound("invitation not found");       
        if (invitation.InviteeEmail != currentUser.Email)
            return Forbid();
        if (invitation.Status == InvitationStatus.Pending)
            invitation.Status = InvitationStatus.Declined;
        else
            return BadRequest("Invitation Status is not Pending");
        var workspaceMember = new WorkspaceMember
        {
            WorkspaceId = invitation.WorkspaceId,
            UserId = currentUser.Id,
            Role = WorkspaceRole.Member
        };
        _context.WorkspaceMembers.Add(workspaceMember);
        await _context.SaveChangesAsync();
        var member = new WorkspaceMemberDto
        {
            Id = workspaceMember.Id,
            WorkspaceId = workspaceMember.WorkspaceId,
            UserId = workspaceMember.UserId,
            Role = workspaceMember.Role,
            JoinedAt = workspaceMember.JoinedAt
        };
        return CreatedAtAction(
            nameof(WorkspaceMembersController.GetWorkspaceMemberById),
            "WorkspaceMembers",
            new { id = member.Id },
            member
        );
    }

    // owner cancels an invitation
    // DELETE /api/workspaceinvitations/{id}
    [HttpDelete("{id}")]
    public async Task<IActionResult>  DeleteWorkspaceInvitation(int id)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var invitation = await _context.WorkspaceInvitations
            .FirstOrDefaultAsync(i => i.Id == id);
        if (invitation is null)
            return NotFound();
        if (invitation.InviterUserId != currentUser.Id)
            return Forbid();
        if (invitation.Status != InvitationStatus.Pending)
            return BadRequest("Only pending invitations can be cancelled.");
        // consider keeping the invitation and changing its status to cancel 
        // invitation.Status = InvitationStatus.Cancelled;
        _context.WorkspaceInvitations.Remove(invitation);
        await _context.SaveChangesAsync();            
        return NoContent();                   
    }
    
}