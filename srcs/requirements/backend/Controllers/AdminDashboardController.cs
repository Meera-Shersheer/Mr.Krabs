using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using backend.Data;
using backend.Dtos;

namespace backend.Controllers;

// TODO(auth-merge): Enforce Admin role/policy authorization after merging auth branch
[Route("api/admin/dashboard")]
[ApiController]
public class AdminDashboardController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IHostEnvironment _environment;

    public AdminDashboardController(AppDbContext context, IHostEnvironment environment)
    {
        _context = context;
        _environment = environment;
    }

    [HttpGet]
    [ProducesResponseType<AdminDashboardSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminDashboardSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        var summary = new AdminDashboardSummaryDto
        {
            TotalUsers = await _context.Users.CountAsync(cancellationToken),
            TotalWorkspaces = await _context.Workspaces.CountAsync(cancellationToken)
        };

        Response.Headers.CacheControl = "no-store";
        return Ok(summary);
    }
}
