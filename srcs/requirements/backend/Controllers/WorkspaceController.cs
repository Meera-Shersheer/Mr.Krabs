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
public class WorkspacesController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public WorkspacesController(AppDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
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
                CreatedAt = member.Workspace.CreatedAt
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
                CreatedAt = member.Workspace.CreatedAt                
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
                CreatedAt = member.Workspace.CreatedAt                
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
        _context.Workspaces.Add(workspace);
        _context.WorkspaceMembers.Add(member);
        await _context.SaveChangesAsync();
        var workspaceDto = new WorkspaceDto
        {
            Id = workspace.Id,
            Name = workspace.Name,
            Type = workspace.Type,
            IsOwner = member.Role == WorkspaceRole.Owner,
            CreatedAt = workspace.CreatedAt               
        };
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
        workspace.Name = w.Name;
        await _context.SaveChangesAsync();   
        return NoContent();            
    }

    // Delete an organization workspace
    // user cant delete a personal workspace
    [HttpDelete("{id}")]
    public async Task<IActionResult>  DeleteWorkspace(int id)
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
            && member.Role == WorkspaceRole.Owner
            && member.Workspace.Type == WorkspaceType.Organization)
            .Select(member => member.Workspace)
            .FirstOrDefaultAsync();
        if (workspace is null)
            return Forbid(); // User is not the workspace owner or  not org workspace              
        _context.Workspaces.Remove(workspace);
        await _context.SaveChangesAsync();   
        return NoContent();            
    }        

}

