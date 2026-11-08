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
    [HttpGet("{workspaceId}/members")]
    public async Task<ActionResult<List<WorkspaceMemberDto>>> GetAllWorkspaceMembers(int workspaceId)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized(); 
        var isMember = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization);
        if (!isMember)
            return NotFound(); // resource hiding that's why im not using Forbid()       
        var members = await _context.WorkspaceMembers
            .Where(member => member.WorkspaceId == workspaceId)
            .Select(member => new WorkspaceMemberDto
            {
                Id = member.Id,
                WorkspaceId = member.WorkspaceId,
                UserId = member.UserId,
                Role = member.Role,
                JoinedAt = member.JoinedAt
            })    
            .ToListAsync();
        return Ok(members);
    }


    // GET /api/workspaces/{workspaceId}/members/{userId}
    [HttpGet("{workspaceId}/members/{userId}")]
    public async Task<ActionResult<WorkspaceMemberDto>> GetWorkspaceMemberById(int workspaceId, string userId)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized(); 
        var isMember = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization);
        if (!isMember)
            return NotFound(); // resource hiding that's why im not using Forbid()       
        var workspaceMember = await _context.WorkspaceMembers
            .Where(member => 
            member.WorkspaceId == workspaceId
            && member.UserId == userId)
            .Select(member => new WorkspaceMemberDto
            {
                Id = member.Id,
                WorkspaceId = member.WorkspaceId,
                UserId = member.UserId,
                Role = member.Role,
                JoinedAt = member.JoinedAt
            })    
            .FirstOrDefaultAsync();
        if (workspaceMember is null)
            return NotFound();
        return Ok(workspaceMember);
    }    

    // transfer ownership
    // PUT /api/workspaces/{workspaceId}/owner
    [HttpPut("{workspaceId}/owner")]
    public async Task<IActionResult> UpdateWorkspaceMember(int workspaceId, UpdateWorkspaceMemberDto w)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized(); 
        var currentOwner = await _context.WorkspaceMembers
            .FirstOrDefaultAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Owner);
        if (currentOwner is null)
            return NotFound(); 
        var newOwner = await _context.WorkspaceMembers
            .FirstOrDefaultAsync(member =>
                member.UserId == w.UserId &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Member);
        if (newOwner is null)
            return NotFound();                 
        currentOwner.Role = WorkspaceRole.Member;
        newOwner.Role = WorkspaceRole.Owner;
        await _context.SaveChangesAsync();
        return NoContent();        
    }

    // The Owner removes members 
    // The Owner cannot remove themselves through this endpoint
    // DELETE /api/workspaces/{workspaceId}/members/{userId}
    [HttpDelete("{workspaceId}/members/{userId}")]
    public async Task<IActionResult>  DeleteWorkspaceMemberByRemoving(int workspaceId, string userId)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var owner = await _context.WorkspaceMembers
            .FirstOrDefaultAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Owner);
        if (owner is null)
            return NotFound(); 
        var workspaceMember = await _context.WorkspaceMembers
            .FirstOrDefaultAsync(member =>
                member.UserId == userId &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Member);
        if (workspaceMember is null)
            return NotFound(); 
        _context.WorkspaceMembers.Remove(workspaceMember);
        await _context.SaveChangesAsync();   
        return NoContent();            
    }     

    // members leaving
    // DELETE /api/workspaces/{workspaceId}/members/me
    [HttpDelete("{workspaceId}/members/me")]
    public async Task<IActionResult>  DeleteWorkspaceMemberByLeaving(int workspaceId)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized(); 
        var workspaceMember = await _context.WorkspaceMembers
            .FirstOrDefaultAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId &&
                member.Workspace.Type == WorkspaceType.Organization &&
                member.Role == WorkspaceRole.Member);
        if (workspaceMember is null)
            return NotFound(); 
        _context.WorkspaceMembers.Remove(workspaceMember);
        await _context.SaveChangesAsync();                     
        return NoContent();                    
    }
}
