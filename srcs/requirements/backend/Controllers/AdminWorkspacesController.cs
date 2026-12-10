using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using backend.Data;
using backend.Dtos;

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
}
