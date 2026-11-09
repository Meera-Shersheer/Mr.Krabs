using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using backend.Data;
using backend.Models;
using backend.Dtos;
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

    // GET /api/workspaceinvitations/sent
    // POST /api/workspaceinvitations
    // POST /api/workspaceinvitations/{id}/accept
    // POST /api/workspaceinvitations/{id}/decline
    // DELETE /api/workspaceinvitations/{id}
    
}