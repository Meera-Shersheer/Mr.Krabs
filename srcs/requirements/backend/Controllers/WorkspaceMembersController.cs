using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using backend.Data;
using backend.Models;
using backend.Dtos;

namespace backend.Controllers;


[Authorize]
[Route("api/workspaces/{workspaceId}/members")]
[ApiController]
public class WorkspaceMembersController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public WorkspaceMembersController(AppDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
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
                JoinedAt = member.JoinedAt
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
                JoinedAt = member.JoinedAt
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
    public async Task<IActionResult> UpdateWorkspaceMember(int workspaceId, string userId)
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
            .FirstOrDefaultAsync(member =>
                member.UserId == userId &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Member);
        if (newOwner is null)
            return NotFound("Target user is not a member of this workspace.");                 
        currentOwner.Role = WorkspaceRole.Member;
        newOwner.Role = WorkspaceRole.Owner;
        await _context.SaveChangesAsync();
        return NoContent();        
    }

    // The Owner removes members 
    // The Owner cannot remove themselves through this endpoint
    // DELETE /api/workspaces/{workspaceId}/members/{userId}
    [HttpDelete("{userId}")]
    public async Task<IActionResult>  DeleteWorkspaceMemberByRemoving(int workspaceId, string userId)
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
            .FirstOrDefaultAsync(member =>
                member.UserId == userId &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Member);
        if (workspaceMember is null)
            return NotFound("workspace Member not found"); 
        _context.WorkspaceMembers.Remove(workspaceMember);
        await _context.SaveChangesAsync();   
        return NoContent();            
    }     

    // members leaving
    // DELETE /api/workspaces/{workspaceId}/members/me
    [HttpDelete("me")]
    public async Task<IActionResult>  DeleteWorkspaceMemberByLeaving(int workspaceId)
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
            .FirstOrDefaultAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Member);
        if (workspaceMember is null)
            return NotFound("workspace Member not found"); 
        _context.WorkspaceMembers.Remove(workspaceMember);
        await _context.SaveChangesAsync();                     
        return NoContent();                    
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
